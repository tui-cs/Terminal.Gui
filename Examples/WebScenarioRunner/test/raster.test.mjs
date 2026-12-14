import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { existsSync } from 'node:fs';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright-core';

const externalUrl = process.env.RASTER_TEST_URL;
const port = process.env.RASTER_TEST_PORT ?? '5180';
const url = externalUrl ?? 'http://127.0.0.1:' + port;

const options = {
    skip: !externalUrl && !['win32', 'linux', 'darwin'].includes(process.platform),
    timeout: 75000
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
        await page.locator('#scenario-picker summary').click();
        await page.locator('#scenario option[value="Images"]').click();
        await page.locator('#scenario-selection').getByText('Images', { exact: true }).waitFor();
        await page.getByRole('button', { name: 'Run', exact: true }).click();
        await page.getByText('Running Images', { exact: true }).waitFor();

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
        const getVisibleColors = async () => {
            const screenshot = await page.locator('.xterm-screen').screenshot({ scale: 'css' });
            return page.evaluate(countColorBars, screenshot.toString('base64'));
        };
        async function countColorBars(png) {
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
        }
        const colors = await getVisibleColors();
        assert(colors.every(count => count >= 20), 'Expected visible red, green, and blue bars, got ' + colors.join(', '));
        if (protocol === 'Kitty') {
            const fireButton = await page.waitForFunction(() => {
                const buffer = terminal.buffer.active;
                for (let y = 0; y < terminal.rows; y++) {
                    const x = buffer.getLine(buffer.viewportY + y)?.translateToString().indexOf('Start Fire') ?? -1;
                    if (x >= 0) return { x, y };
                }
            });
            const fire = await fireButton.jsonValue();
            // Codex - GPT-6
            // A screenshot after the animation advances misses blank frames between placements.
            // Track a pixel inside the red bar on every browser frame, starting before the click.
            const monitor = await page.evaluateHandle(selector => {
                const canvas = document.querySelector(selector);
                const { data } = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height);
                const red = [];
                for (let i = 0; i < data.length; i += 4) {
                    if (data[i] > 170 && data[i + 1] < 100 && data[i + 2] < 100 && data[i + 3]) red.push(i / 4);
                }
                if (!red.length) throw new Error('Missing red bar before starting fire');
                const pixel = red[Math.floor(red.length / 2)];
                const x = pixel % canvas.width;
                const y = Math.floor(pixel / canvas.width);
                const result = { frames: 0, missing: 0 };
                function sample() {
                    const layer = document.querySelector(selector);
                    const rgba = layer?.getContext('2d').getImageData(x, y, 1, 1).data;
                    result.frames++;
                    if (!rgba || !rgba[3]) result.missing++;
                    result.request = requestAnimationFrame(sample);
                }
                sample();
                return result;
            }, selector);
            await page.mouse.click(screen.x + (fire.x + 0.5) * screen.width / cols,
                screen.y + (fire.y + 0.5) * screen.height / rows);

            const fireFrame = previous => {
                const canvas = document.querySelector('.kitty-fire-layer');
                if (!canvas) return;
                const { data } = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height);
                let signature = 0;
                for (let i = 0; i < data.length; i += 4) {
                    if (data[i] > 170 && data[i + 2] < 100 && data[i + 3] > 0) {
                        signature = (signature + i * data[i]) >>> 0;
                    }
                }
                return signature && signature !== previous ? signature : undefined;
            };
            // Large raw Kitty frames can take longer to reach the browser on WSL.
            const frame = await page.waitForFunction(fireFrame, undefined, { timeout: 25000 });
            await page.waitForFunction(fireFrame, await frame.jsonValue(), { timeout: 25000 });
            assert.equal(await page.getByText('Running Images', { exact: true }).count(), 1);
            const fireColors = await getVisibleColors();
            const { frames, missing } = await monitor.evaluate(result => {
                cancelAnimationFrame(result.request);
                return result;
            });
            assert(frames > 1);
            assert.equal(missing, 0, `Kitty test card disappeared in ${missing} of ${frames} frames during fire`);
            assert(fireColors.every(count => count >= 20),
                'Expected the test card to stay visible during Kitty fire, got ' + fireColors.join(', '));
        }
        await page.getByRole('button', { name: 'Stop', exact: true }).click();
        if (protocol === 'Kitty') {
            await page.locator('#scenario-picker summary').click();
            await page.locator('#scenario option[value="Mandelbrot"]').click();
            await page.getByRole('button', { name: 'Run', exact: true }).click();
            await page.getByText('Running Mandelbrot', { exact: true }).waitFor();
            await page.waitForFunction(() => {
                const buffer = terminal.buffer.active;
                let progressRow = -1;
                let kittyActive = false;
                for (let y = 0; y < terminal.rows; y++) {
                    const line = buffer.getLine(buffer.viewportY + y)?.translateToString() ?? '';
                    if (line.includes('Fire progress:')) progressRow = y;
                    if (/Kitty\s+yes\s+.*active/.test(line)) kittyActive = true;
                }
                if (!kittyActive || progressRow < 0) return false;
                return Array.from(document.querySelectorAll('.kitty-fire-layer')).some(canvas => {
                    const row = parseFloat(canvas.style.top) * terminal.rows / 100;
                    if (Math.abs(row - progressRow) > 1) return false;
                    const { data } = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height);
                    return data.some((value, i) => i % 4 === 3 && value > 0);
                });
            }, undefined, { timeout: 25000 });
            await page.getByRole('button', { name: 'Stop', exact: true }).click();
        }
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
