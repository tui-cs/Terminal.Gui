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

const options = {
    skip: !externalUrl && !['win32', 'linux', 'darwin'].includes(process.platform),
    timeout: 45000
};

test('Images renders Kitty graphics through the host PTY', options, () => testRaster('Kitty'));
test('Images renders Sixel through the host PTY', options, () => testRaster('Sixel'));

async function testRaster(protocol) {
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

        const protocolButton = await page.waitForFunction(protocol => {
            const buffer = terminal.buffer.active;
            const lines = Array.from({ length: terminal.rows }, (_, y) =>
                buffer.getLine(buffer.viewportY + y)?.translateToString() ?? '');
            if (!lines.some(line => new RegExp(protocol + '\\s+yes').test(line))) return;
            const y = lines.findIndex(line => line.includes('Raster protocol:'));
            const x = lines[y]?.indexOf(protocol) ?? -1;
            if (x >= 0) return { x, y, cols: terminal.cols, rows: terminal.rows };
        }, protocol);
        const button = await protocolButton.jsonValue();
        const screen = await page.locator('.xterm-screen').boundingBox();
        await page.mouse.click(screen.x + (button.x + 0.5) * screen.width / button.cols,
            screen.y + (button.y + 0.5) * screen.height / button.rows);

        const tab = await page.waitForFunction(() => {
            const buffer = terminal.buffer.active;
            for (let y = 0; y < terminal.rows; y++) {
                const text = buffer.getLine(buffer.viewportY + y)?.translateToString() ?? '';
                const x = text.indexOf('Raster graphics');
                if (x >= 0) return { x, y, cols: terminal.cols, rows: terminal.rows };
            }
        });
        const { x, y, cols, rows } = await tab.jsonValue();
        await page.mouse.click(screen.x + (x + 3) * screen.width / cols, screen.y + (y + 0.5) * screen.height / rows);

        await page.waitForFunction(protocol => {
            const buffer = terminal.buffer.active;
            for (let y = buffer.viewportY; y < buffer.viewportY + terminal.rows; y++) {
                const text = buffer.getLine(y)?.translateToString() ?? '';
                if (new RegExp(protocol + '\\s+yes\\s+.*active').test(text)) return true;
            }
            return false;
        }, protocol);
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
        if (protocol === 'Kitty') {
            assert.match(output, /\x1b_Ga=t,/);
            assert.match(output, /\x1b_Ga=p,/);
        } else {
            assert.match(output, /\x1bP[0-9;]*q/);
        }
        const image = await raster.jsonValue();
        const { width, height } = image;
        assert(width > 1 && height > 1);
        const selector = 'canvas.xterm-image-layer-top';
        await page.locator(selector).waitFor({ state: 'visible' });
        await page.waitForFunction(selector => {
            const canvas = document.querySelector(selector);
            if (!canvas) return false;
            const { data } = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height);
            return data.some((value, index) => index % 4 === 3 && value > 0);
        }, selector);
        // Check the composited browser output as well as the image layer. Kitty
        // placements can be below the text canvas, where an opaque background hides them.
        const screenshot = await page.locator('.xterm-screen').screenshot({ scale: 'css' });
        const colors = await page.evaluate(async png => {
            const image = new Image();
            image.src = 'data:image/png;base64,' + png;
            await image.decode();
            const canvas = new OffscreenCanvas(image.width, image.height);
            const context = canvas.getContext('2d');
            context.drawImage(image, 0, 0);
            const { data } = context.getImageData(0, 0, canvas.width, canvas.height);
            const counts = [0, 0, 0];
            for (let i = 0; i < data.length; i += 4) {
                for (let channel = 0; channel < 3; channel++) {
                    if (data[i + channel] > 170 && data[i + (channel + 1) % 3] < 100
                        && data[i + (channel + 2) % 3] < 100) counts[channel]++;
                }
            }
            return counts;
        }, screenshot.toString('base64'));
        assert(colors.every(count => count > 30), 'Expected visible red, green, and blue bars, got ' + colors.join(', '));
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
}
