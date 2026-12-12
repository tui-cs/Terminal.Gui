import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { existsSync } from 'node:fs';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright-core';

const externalUrl = process.env.SIXEL_TEST_URL;
const port = process.env.SIXEL_TEST_PORT ?? '5180';
const url = externalUrl ?? 'http://127.0.0.1:' + port;

test('Images detects Sixel and renders the raster tab through the host PTY', {
    skip: !externalUrl && !['win32', 'linux', 'darwin'].includes(process.platform),
    timeout: 45000
}, async () => {
    const server = externalUrl ? undefined : spawn(process.execPath, [fileURLToPath(new URL('../server.mjs', import.meta.url))], {
        env: { ...process.env, PORT: port },
        stdio: ['ignore', 'pipe', 'inherit'],
        windowsHide: true
    });
    const serverClosed = server && once(server, 'close');
    const executablePath = process.env.BROWSER_EXECUTABLE;
    const channel = !executablePath && process.platform === 'win32' && !existsSync(chromium.executablePath())
        ? 'msedge'
        : undefined;
    let browser;
    try {
        if (server) {
            await Promise.race([
                once(server.stdout, 'data'),
                serverClosed.then(([code]) => { throw new Error('Test host exited with code ' + code); })
            ]);
        }
        browser = await chromium.launch({ executablePath, channel });
        const page = await browser.newPage({ viewport: { width: 1450, height: 950 } });
        page.setDefaultTimeout(10000);
        let output = '';
        page.on('websocket', socket => socket.on('framereceived', ({ payload }) => {
            output += payload;
        }));
        await page.goto(url);
        await page.locator('#scenario').selectOption('Images');
        await page.getByRole('button', { name: 'Run', exact: true }).click();

        const tab = await page.waitForFunction(() => {
            const buffer = terminal.buffer.active;
            for (let y = 0; y < terminal.rows; y++) {
                const text = buffer.getLine(buffer.viewportY + y)?.translateToString() ?? '';
                const x = text.indexOf('Raster graphics');
                if (x >= 0) return { x, y, cols: terminal.cols, rows: terminal.rows };
            }
        });
        const { x, y, cols, rows } = await tab.jsonValue();
        const screen = await page.locator('.xterm-screen').boundingBox();
        await page.mouse.click(screen.x + (x + 3) * screen.width / cols, screen.y + (y + 0.5) * screen.height / rows);

        await page.waitForFunction(() => {
            const buffer = terminal.buffer.active;
            for (let y = buffer.viewportY; y < buffer.viewportY + terminal.rows; y++) {
                const text = buffer.getLine(y)?.translateToString() ?? '';
                if (/Sixel\s+yes\s+.*active;/.test(text)) return true;
            }
            return false;
        });
        const raster = await page.waitForFunction(() => {
            const buffer = terminal.buffer.active;
            for (let y = buffer.viewportY; y < buffer.viewportY + terminal.rows; y++) {
                for (let x = 0; x < terminal.cols; x++) {
                    const image = imageAddon?.getImageAtBufferCell(x, y);
                    if (!image) continue;
                    const { data } = image.getContext('2d').getImageData(0, 0, image.width, image.height);
                    return data.some((value, index) => index % 4 === 3 && value > 0) &&
                        { width: image.width, height: image.height };
                }
            }
            return false;
        });
        assert.match(output, /\x1bP[0-9;]*q/);
        const { width, height } = await raster.jsonValue();
        assert(width > 1 && height > 1);
        await page.locator('canvas.xterm-image-layer-top').waitFor({ state: 'visible' });
        await page.waitForFunction(() => {
            const canvas = document.querySelector('canvas.xterm-image-layer-top');
            const { data } = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height);
            return data.some((value, index) => index % 4 === 3 && value > 0);
        });
        await page.getByRole('button', { name: 'Stop', exact: true }).click();
    } finally {
        try {
            await browser?.close();
        } finally {
            if (server) {
                server.kill();
                await serverClosed;
            }
        }
    }
});
