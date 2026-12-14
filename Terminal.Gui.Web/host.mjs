import { execFileSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { createServer } from 'node:http';
import { createRequire } from 'node:module';

// ConPTY startup requires the executable's full path on Windows.
export const dotnet = process.platform === 'win32'
    ? execFileSync('where.exe', ['dotnet.exe'], { encoding: 'utf8' }).trim().split(/\r?\n/, 1)[0]
    : 'dotnet';

// Only server-supplied argument lists can be launched. An empty key selects the default app.
export function startTerminalHost({
    entry, applications, cwd, selector = 'app', json = new Map(), stopHeader,
    port = Number(process.env.PORT ?? 5178)
}) {
    const baseUrl = new URL('http://127.0.0.1:' + port);
    // Resolve the native module and browser assets from the embedding project's install.
    const require = createRequire(entry);
    const pty = require('node-pty');
    const { WebSocket, WebSocketServer } = require('ws');
    const assets = new Map([
        ['/', [new URL('index.html', entry), 'text/html']],
        ['/app.js', [new URL('app.js', entry), 'text/javascript']],
        ['/terminal-gui.js', [new URL('terminal.js', import.meta.url), 'text/javascript']],
        ['/terminal-gui.css', [new URL('terminal.css', import.meta.url), 'text/css']],
        ['/xterm.js', [require.resolve('@xterm/xterm'), 'text/javascript']],
        ['/xterm.css', [require.resolve('@xterm/xterm/css/xterm.css'), 'text/css']],
        ['/image.js', [require.resolve('@xterm/addon-image'), 'text/javascript']],
        ['/unicode-graphemes.js', [require.resolve('@xterm/addon-unicode-graphemes'), 'text/javascript']],
        ['/webgl.js', [require.resolve('@xterm/addon-webgl'), 'text/javascript']],
        ['/fit.js', [require.resolve('@xterm/addon-fit'), 'text/javascript']]
    ]);

    const server = createServer((request, response) => {
        if (stopHeader && request.headers.host === baseUrl.host && request.method === 'POST' && request.url === '/shutdown'
            && request.headers.origin === undefined && request.headers[stopHeader] === '1') {
            response.writeHead(200, { 'Content-Type': 'application/json', Connection: 'close' });
            response.end(JSON.stringify({ pid: process.pid }), shutdown);
            return;
        }

        if (request.headers.host !== baseUrl.host || request.method !== 'GET') {
            response.writeHead(403).end();
            return;
        }
        if (json.has(request.url)) {
            response.writeHead(200, { 'Content-Type': 'application/json' }).end(JSON.stringify(json.get(request.url)));
            return;
        }
        const asset = assets.get(request.url);
        if (!asset) {
            response.writeHead(404).end();
            return;
        }
        const [path, contentType] = asset;
        response.writeHead(200, { 'Content-Type': contentType + '; charset=utf-8' })
            .end(readFileSync(path));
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

        if (!URL.canParse(request.url, baseUrl)) {
            socket.end('HTTP/1.1 400 Bad Request\r\n\r\n');
            return;
        }
        const url = new URL(request.url, baseUrl);
        const args = applications.get(url.searchParams.get(selector) ?? '');
        const cols = Number(url.searchParams.get('cols'));
        const rows = Number(url.searchParams.get('rows'));
        const kitty = url.searchParams.get('kitty') === '1';
        if (url.pathname !== '/session' || !args || !validSize(cols, 500) || !validSize(rows, 250)) {
            socket.end('HTTP/1.1 400 Bad Request\r\n\r\n');
            return;
        }

        sockets.handleUpgrade(request, socket, head, client => {
            let terminal;
            try {
                terminal = pty.spawn(dotnet, args, {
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
                client.close(1011, 'Unable to start application');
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
                    client.close(exitCode === 0 ? 1000 : 1011, 'Application exited (' + exitCode + ')');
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

    process.once('SIGINT', shutdown);
    process.once('SIGTERM', shutdown);
    server.listen(port, baseUrl.hostname, () => console.log('Terminal.Gui at ' + baseUrl.href));
}
