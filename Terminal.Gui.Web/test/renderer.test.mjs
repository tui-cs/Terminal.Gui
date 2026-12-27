// Codex - GPT-6
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { existsSync } from 'node:fs';
import { test } from 'node:test';
import { chromium } from 'playwright-core';

test('a default terminal renders mixed glyphs and graphics without scenario settings', { timeout: 45000 }, async t => {
    const port = process.env.TEST_PORT ?? '5181';
    const server = spawn(process.execPath, ['server.mjs'], {
        env: { ...process.env, PORT: port }, stdio: ['ignore', 'pipe', 'inherit']
    });
    const closed = once(server, 'close');
    t.after(async () => {
        server.kill();
        await closed;
    });
    await Promise.race([
        once(server.stdout, 'data'),
        closed.then(([code]) => { throw new Error('Host exited with code ' + code); })
    ]);
    const executablePath = process.env.BROWSER_EXECUTABLE;
    const channel = !executablePath && process.platform === 'win32' && !existsSync(chromium.executablePath())
        ? 'msedge' : undefined;
    const browser = await chromium.launch({ executablePath, channel });
    t.after(() => browser.close());
    const page = await browser.newPage();
    page.setDefaultTimeout(5000);
    // Keep the installed host and renderer, but supply deterministic PTY output.
    await page.route('**/app.js', route => route.fulfill({
        contentType: 'text/javascript',
        body: `
            import { createTerminalGui } from './terminal-gui.js';
            window.client = createTerminalGui(document.querySelector('#counter'), {
                onClose() { window.sessionClosed = true; }
            });
            client.connect();
        `
    }));
    let socket;
    await page.routeWebSocket(/\/session\?/, ws => { socket = ws; });
    await page.goto('http://127.0.0.1:' + port);
    await page.waitForFunction(() => client.connected);

    await t.test('wide and combining graphemes keep their cell widths across writes', async () => {
        const samples = [
            ['界', '', 2],
            ['😀', '', 2],
            ['👩‍', '💻', 2],
            ['👨‍👩‍', '👧‍👦', 2],
            ['e', '\u0301', 1],
            ['🇵', '🇹', 2],
            ['✈', '\uFE0F', 2],
            ['👍', '🏽', 2],
            ['น้', 'ำ', 1],
            ['ນ້', 'ຳ', 1],
            ['ｶ', 'ﾞ', 1],
            ['☰', '', 2],
            ['䷀', '', 2],
            ['⿼', '', 2]
        ];
        for (const [first, second, width] of samples) {
            const cells = await page.evaluate(async ([first, second]) => {
                const terminal = client.terminal;
                terminal.reset();
                for (const chunk of [first, second + '|']) {
                    await new Promise(resolve => terminal.write(chunk, resolve));
                }
                const buffer = terminal.buffer.active;
                const line = buffer.getLine(0);
                return {
                    grapheme: line.getCell(0).getChars(),
                    width: line.getCell(0).getWidth(),
                    markerColumn: buffer.cursorX - 1
                };
            }, [first, second]);
            assert.deepEqual(cells, { grapheme: first + second, width, markerColumn: width });
        }
    });

    await page.evaluate(() => client.terminal.reset());

    await t.test('preserve both spacing marks and joined text across writes', async () => {
        socket.send(' ');
        await page.waitForFunction(() => client.terminal.buffer.active.cursorX === 1);
        socket.send('ำ ຳ ﾞ ﾟ น้ำ ນ້ຳ ｶﾞ é \uFFFC \uFFFC');
        await page.waitForFunction(() => document.querySelectorAll('.object-replacement').length === 2);
        const cells = await page.evaluate(() => {
            const buffer = client.terminal.buffer.active;
            return Array.from({ length: buffer.cursorX }, (_, x) => buffer.getLine(0).getCell(x).getChars());
        });
        assert.deepEqual(cells, [' ', 'ำ', ' ', 'ຳ', ' ', 'ﾞ', ' ', 'ﾟ', ' ', 'น้ำ', ' ', 'ນ້ຳ', ' ', 'ｶﾞ', ' ', 'é', ' ', '\uFFFC', ' ', '\uFFFC']);
        socket.send('\x1b[2J\x1b[H');
        await page.locator('.object-replacement').waitFor({ state: 'detached' });
    });

    await t.test('display and delete a raw Kitty overlay', async () => {
        socket.send('\x1b_Ga=T,f=32,i=42,p=1,s=1,v=1,c=2,r=1,z=-1,C=1,q=2,m=0;/wAA/w==\x1b\\');
        const overlay = page.locator('.kitty-overlay');
        await overlay.waitFor();
        assert.deepEqual(await overlay.evaluate(canvas =>
            [...canvas.getContext('2d').getImageData(0, 0, 1, 1).data]), [255, 0, 0, 255]);
        // Repaint text under the placement and wait for each write to reach xterm.
        for (const text of ['aa', 'bb', 'cc']) {
            socket.send('\x1b[H' + text);
            await page.waitForFunction(text =>
                client.terminal.buffer.active.getLine(0).translateToString().startsWith(text), text);
            assert.deepEqual(await overlay.evaluate(canvas =>
                [...canvas.getContext('2d').getImageData(0, 0, 1, 1).data]), [255, 0, 0, 255]);
        }
        socket.send('\x1b_Ga=d,d=i,i=42\x1b\\');
        await overlay.waitFor({ state: 'detached' });
    });

    await t.test('layer a native Kitty overlay above a repainted image and delete it independently', async () => {
        const native = page.locator('.kitty-native');
        const overlay = page.locator('.kitty-overlay');
        socket.send('\x1b[H\x1b_Ga=T,f=32,i=44,s=1,v=1,z=1,C=1,q=2,m=0;/wAA/w==\x1b\\');
        await overlay.waitFor();
        socket.send('\x1b[H\x1b_Ga=T,f=32,i=45,s=1,v=1,z=-1,C=1,q=2,m=0;AAD//w==\x1b\\');
        await native.waitFor();
        assert.equal(await overlay.evaluate(canvas => canvas.clientWidth), 1);
        assert(await overlay.evaluate(canvas => Number(canvas.style.zIndex))
            > await native.evaluate(canvas => Number(canvas.style.zIndex)));
        socket.send('\x1b_Ga=d,d=i,i=44\x1b\\');
        await overlay.waitFor({ state: 'detached' });
        assert(await native.isVisible());
        socket.send('\x1b_Ga=d,d=i,i=45\x1b\\');
        await native.waitFor({ state: 'detached' });
    });

    await t.test('preserve native Kitty pixel size and placement across text repaints', async () => {
        const pixels = Buffer.alloc(13 * 7 * 4, Buffer.from([255, 0, 0, 255]));
        socket.send('\x1b[3;4H\x1b_Ga=T,f=32,i=43,p=1,s=13,v=7,z=-1,C=1,q=2,m=0;'
            + pixels.toString('base64') + '\x1b\\');
        const native = page.locator('.kitty-native');
        await native.waitFor();
        socket.send('\x1b[3;4Hrepaint');
        await page.waitForFunction(() => client.terminal.buffer.active.getLine(2).translateToString().includes('repaint'));
        assert.deepEqual(await native.evaluate(canvas => [
            canvas.clientWidth, canvas.clientHeight,
            Math.round(parseFloat(canvas.style.left) * client.terminal.cols / 100),
            Math.round(parseFloat(canvas.style.top) * client.terminal.rows / 100),
            ...canvas.getContext('2d').getImageData(12, 6, 1, 1).data
        ]), [13, 7, 3, 2, 255, 0, 0, 255]);
        socket.send('\x1b_Ga=d,d=i,i=43\x1b\\');
        await native.waitFor({ state: 'detached' });
    });

    await t.test('paint Sixel alongside an existing Kitty placement', async () => {
        // Green Kitty image at the origin and red Sixel image three rows below.
        socket.send('\x1b[H\x1b_Ga=t,f=32,i=7,s=1,v=1,q=2,m=0;AP8A/w==\x1b\\'
            + '\x1b_Ga=p,i=7,p=1,x=0,y=0,w=1,h=1,c=2,r=1,z=-1,C=1,q=2\x1b\\');
        const hasColors = includeSixel => {
            const layer = document.querySelector('.xterm-image-layer-top');
            if (!layer) return false;
            const context = layer.getContext('2d');
            const green = context.getImageData(1, 1, 1, 1).data;
            if (green[1] < 200 || !green[3]) return false;
            if (!includeSixel) return true;
            const y = Math.round(layer.height * 3 / client.terminal.rows);
            const red = context.getImageData(1, y + 1, 1, 1).data;
            return red[0] > 200 && red[1] < 30 && red[3] === 255;
        };
        await page.waitForFunction(hasColors, false);
        socket.send('\x1b[4;1H\x1bP0;0;0q#1;2;100;0;0#1!12~\x1b\\');
        await page.waitForFunction(hasColors, true);
    });

    await t.test('disconnect clears painted cell backgrounds without an application exit sequence', async () => {
        await page.evaluate(() => {
            client.imageAddon.reset();
            client.terminal.reset();
        });
        const screen = page.locator('.xterm-screen');
        const blank = await screen.screenshot();
        socket.send('\x1b[?1049h\x1b[4;4H\x1b[48;2;255;0;0m        \x1b[0m\x1b[H');
        await page.waitForFunction(() => client.terminal.buffer.active.getLine(3).getCell(3).getBgColor() === 0xff0000);
        assert(!(await screen.screenshot()).equals(blank), 'Expected a visible red background');
        await page.evaluate(() => client.disconnect());
        await page.waitForFunction(() => window.sessionClosed);
        assert((await screen.screenshot()).equals(blank), 'Disconnect left a visible background');
    });
});
