import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { createServer } from 'node:http';
import { fileURLToPath } from 'node:url';
import pty from 'node-pty';
import { WebSocket, WebSocketServer } from 'ws';

const port = Number(process.env.PORT ?? 5178);
const baseUrl = new URL('http://127.0.0.1:' + port);
const cwd = fileURLToPath(new URL('../../', import.meta.url));
const runner = process.env.SCENARIO_RUNNER_DLL ??
    fileURLToPath(new URL('../ScenarioRunner/bin/Debug/net10.0/ScenarioRunner.dll', import.meta.url));
// ConPTY startup requires the executable's full path on Windows.
const dotnet = process.platform === 'win32'
    ? execFileSync('where.exe', ['dotnet.exe'], { encoding: 'utf8' }).trim().split(/\r?\n/, 1)[0]
    : 'dotnet';
const scenarios = JSON.parse(execFileSync(dotnet, [runner, 'list', '--json'], {
    cwd, encoding: 'utf8', timeout: 15000
}).replace(/^\uFEFF/, ''));
const names = new Set(scenarios.map(scenario => scenario.name));
const supportsSixel = ['win32', 'linux', 'darwin'].includes(process.platform);
const assets = new Map([
    ['/', ['index.html', 'text/html']],
    ['/app.js', ['app.js', 'text/javascript']],
    ['/xterm.js', ['node_modules/@xterm/xterm/lib/xterm.js', 'text/javascript']],
    ['/xterm.css', ['node_modules/@xterm/xterm/css/xterm.css', 'text/css']],
    ['/image.js', ['node_modules/@xterm/addon-image/lib/addon-image.js', 'text/javascript']],
    ['/unicode-graphemes.js', ['node_modules/@xterm/addon-unicode-graphemes/lib/addon-unicode-graphemes.js', 'text/javascript']],
    ['/webgl.js', ['node_modules/@xterm/addon-webgl/lib/addon-webgl.js', 'text/javascript']],
    ['/fit.js', ['node_modules/@xterm/addon-fit/lib/addon-fit.js', 'text/javascript']]
]);

const server = createServer((request, response) => {
    if (request.headers.host === baseUrl.host && request.method === 'POST' && request.url === '/shutdown'
        && request.headers.origin === undefined && request.headers['x-scenario-runner-stop'] === '1') {
        response.writeHead(200, { 'Content-Type': 'application/json', Connection: 'close' });
        response.end(JSON.stringify({ pid: process.pid }), shutdown);
        return;
    }

    if (request.headers.host !== baseUrl.host || request.method !== 'GET') {
        response.writeHead(403).end();
        return;
    }
    if (request.url === '/scenarios') {
        response.writeHead(200, {
            'Content-Type': 'application/json',
            'X-Scenario-Runner-Sixel': supportsSixel ? '1' : '0'
        }).end(JSON.stringify(scenarios));
        return;
    }
    const asset = assets.get(request.url);
    if (!asset) {
        response.writeHead(404).end();
        return;
    }
    const [path, contentType] = asset;
    response.writeHead(200, { 'Content-Type': contentType + '; charset=utf-8' })
        .end(readFileSync(new URL(path, import.meta.url)));
});

const sockets = new WebSocketServer({ noServer: true, maxPayload: 65536 });
const validSize = (value, max) => Number.isInteger(value) && value >= 1 && value <= max;
// Count UTF-16 code units queued for xterm.js, including messages already delivered by the socket.
const outputHighWaterMark = 256 * 1024;
const outputLowWaterMark = outputHighWaterMark / 2;
let stopping = false;

server.on('upgrade', (request, socket, head) => {
    if (stopping || request.headers.host !== baseUrl.host || request.headers.origin !== baseUrl.origin) {
        socket.end('HTTP/1.1 403 Forbidden\r\n\r\n');
        return;
    }

    const url = new URL(request.url, baseUrl);
    const name = url.searchParams.get('scenario');
    const cols = Number(url.searchParams.get('cols'));
    const rows = Number(url.searchParams.get('rows'));
    const kitty = supportsSixel && url.searchParams.get('kitty') === '1';
    if (url.pathname !== '/session' || !names.has(name) || !validSize(cols, 500) || !validSize(rows, 250)) {
        socket.end('HTTP/1.1 400 Bad Request\r\n\r\n');
        return;
    }

    sockets.handleUpgrade(request, socket, head, client => {
        let terminal;
        try {
            terminal = pty.spawn(dotnet, [runner, 'run', name, '--driver', 'ansi'], {
                name: 'xterm-256color', cols, rows, cwd,
                useConptyDll: process.platform === 'win32',
                env: {
                    ...process.env,
                    TERM: 'xterm-256color',
                    COLORTERM: 'truecolor',
                    // Terminal.Gui detects Kitty from the environment rather than a protocol query.
                    ...(kitty ? { TERM_PROGRAM: 'kitty' } : {})
                }
            });
        } catch (error) {
            console.error(error);
            client.close(1011, 'Unable to start ScenarioRunner');
            return;
        }

        let exited = false;
        let outputPaused = false;
        let pendingOutput = 0;
        const outputSubscription = terminal.onData(data => {
            if (client.readyState !== WebSocket.OPEN) return;
            pendingOutput += data.length;
            if (!outputPaused && pendingOutput >= outputHighWaterMark) {
                outputPaused = true;
                terminal.pause();
            }
            client.send(data);
        });
        const exitSubscription = terminal.onExit(({ exitCode }) => {
            exited = true;
            if (client.readyState === WebSocket.OPEN) {
                client.close(exitCode === 0 ? 1000 : 1011, 'Scenario exited (' + exitCode + ')');
            }
        });

        client.on('message', (data, binary) => {
            if (binary || exited) return;
            try {
                const message = JSON.parse(data.toString());
                if (message?.outputConsumed !== undefined) {
                    if (!validSize(message.outputConsumed, pendingOutput)) {
                        client.close(1008, 'Invalid output acknowledgement');
                        return;
                    }
                    pendingOutput -= message.outputConsumed;
                    if (outputPaused && pendingOutput <= outputLowWaterMark) {
                        outputPaused = false;
                        terminal.resume();
                    }
                } else if (typeof message?.input === 'string') {
                    terminal.write(message.input);
                } else if (validSize(message?.cols, 500) && validSize(message.rows, 250)) {
                    terminal.resize(message.cols, message.rows);
                }
            } catch {
                client.close(1008, 'Invalid terminal message');
            }
        });
        client.on('error', () => client.terminate());
        client.once('close', () => {
            outputSubscription.dispose();
            exitSubscription.dispose();
            if (!exited) terminal.kill();
        });
    });
});

function shutdown() {
    if (stopping) return;
    stopping = true;
    for (const client of sockets.clients) client.terminate();
    sockets.close();
    server.close();
    server.closeAllConnections();
    // A native PTY handle can keep the process alive after the HTTP server closes.
    setTimeout(() => process.exit(0), 3000).unref();
}

process.on('SIGINT', shutdown);
process.on('SIGTERM', shutdown);

server.listen(port, baseUrl.hostname, () => console.log('Scenario runner at ' + baseUrl.href));
