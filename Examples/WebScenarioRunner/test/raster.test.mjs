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

for (const action of ['Stop', 'Escape']) {
    test(action + ' clears the initial Images screen including cell backgrounds', options, () =>
        runScenario('Images', async page => {
            await page.waitForFunction(() => {
                const buffer = terminal.buffer.active;
                // The card is rendered asynchronously after its border appears.
                for (let y = 0; y < terminal.rows - 1; y++) {
                    const title = buffer.getLine(buffer.viewportY + y)?.translateToString() ?? '';
                    const x = title.indexOf('Cell ImageView');
                    if (x < 0) continue;
                    const row = buffer.getLine(buffer.viewportY + y + 1);
                    const colors = new Set(Array.from({ length: 24 }, (_, i) => row.getCell(x + i).getBgColor()));
                    return colors.size >= 4;
                }
                return false;
            });
        }, action));
}

test('Images renders native-size Kitty graphics through the host PTY', options, () => testRaster('Kitty', true));
test('Images renders Kitty source crops through the host PTY', options, () => testRaster('Kitty', false));
test('Images renders Sixel through the host PTY', options, () => testRaster('Sixel'));

test('Mandelbrot renders the Kitty fire progress bar through the host PTY', options, () =>
    runScenario('Mandelbrot', checkProgress));

async function checkProgress(page) {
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
        return Array.from(document.querySelectorAll('.kitty-overlay')).some(canvas => {
            const row = parseFloat(canvas.style.top) * terminal.rows / 100;
            if (Math.abs(row - progressRow) > 1) return false;
            const { data } = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height);
            return data.some((value, i) => i % 4 === 3 && value > 0);
        });
    }, undefined, { timeout: 25000 });
}

function testRaster(protocol, nativeSize = false) {
    return runScenario('Images', async (page, getOutput) => {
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

        if (protocol === 'Kitty' && !nativeSize) {
            const checkbox = await page.waitForFunction(() => {
                const buffer = terminal.buffer.active;
                for (let y = 0; y < terminal.rows; y++) {
                    const x = buffer.getLine(buffer.viewportY + y)?.translateToString().indexOf('Exact Kitty sizing') ?? -1;
                    if (x >= 0) return { x, y };
                }
            });
            const { x, y } = await checkbox.jsonValue();
            await page.mouse.click(screen.x + (x + 0.5) * screen.width / button.cols,
                screen.y + (y + 0.5) * screen.height / button.rows);
        }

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
        // The tab transition can briefly clip the card into several slices.
        // Wait for the complete 512 x 320 card before tracking a screen pixel.
        const selector = nativeSize ? 'canvas.kitty-native' : 'canvas.xterm-image-layer-top';
        const raster = await page.waitForFunction(({ selector, nativeSize }) => {
            for (const canvas of document.querySelectorAll(selector)) {
                if (canvas.width < 2 || canvas.height < 2) continue;
                if (nativeSize && Math.abs(canvas.width - canvas.height * 512 / 320) > 2) continue;
                const { data } = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height);
                for (let i = 0; i < data.length; i += 4) {
                    if (data[i] > 170 && data[i + 1] < 100 && data[i + 2] < 100 && data[i + 3]) return canvas;
                }
            }
        }, { selector, nativeSize });
        if (nativeSize) {
            assert.match(getOutput(), /\x1b_Ga=T,[^;]*s=\d+,v=\d+,z=-1,C=1/);
            assert(await raster.evaluate(canvas => canvas.width === canvas.clientWidth && canvas.height === canvas.clientHeight));
        } else if (protocol === 'Kitty') {
            assert.match(getOutput(), /\x1b_Ga=t,/);
            assert.match(getOutput(), /\x1b_Ga=p,/);
        } else {
            assert.match(getOutput(), /\x1bP[0-9;]*q/);
        }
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
            const monitor = await raster.evaluateHandle((canvas, selector) => {
                const { data } = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height);
                const red = [];
                for (let i = 0; i < data.length; i += 4) {
                    if (data[i] > 170 && data[i + 1] < 100 && data[i + 2] < 100 && data[i + 3]) red.push(i / 4);
                }
                if (!red.length) throw new Error('Missing red bar before starting fire');
                const pixel = red[Math.floor(red.length / 2)];
                // A repaint may replace or re-slice a native placement. Follow the
                // same screen pixel even if it belongs to a different canvas.
                const bounds = canvas.getBoundingClientRect();
                const x = bounds.left + (pixel % canvas.width + 0.5) * bounds.width / canvas.width;
                const y = bounds.top + (Math.floor(pixel / canvas.width) + 0.5) * bounds.height / canvas.height;
                const result = { frames: 0, missing: 0 };
                function sample() {
                    const visible = Array.from(document.querySelectorAll(selector)).some(layer => {
                        const rect = layer.getBoundingClientRect();
                        if (x < rect.left || x >= rect.right || y < rect.top || y >= rect.bottom) return false;
                        const col = Math.floor((x - rect.left) * layer.width / rect.width);
                        const row = Math.floor((y - rect.top) * layer.height / rect.height);
                        const [r, g, b, a] = layer.getContext('2d').getImageData(col, row, 1, 1).data;
                        return r > 170 && g < 100 && b < 100 && a > 0;
                    });
                    result.frames++;
                    if (!visible) result.missing++;
                    result.request = requestAnimationFrame(sample);
                }
                sample();
                return result;
            }, selector);
            await page.mouse.click(screen.x + (fire.x + 0.5) * screen.width / cols,
                screen.y + (fire.y + 0.5) * screen.height / rows);

            const fireFrame = previous => {
                const canvas = document.querySelector('.kitty-overlay');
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
    });
}

async function runScenario(scenario, check, action = 'Stop') {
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
        // Exercise both desktop shortcuts regardless of the host running Chromium.
        const mac = action === 'Escape';
        await page.addInitScript(mac => {
            Object.defineProperty(navigator, 'userAgentData', { value: mac ? undefined : { platform: 'Windows' } });
            Object.defineProperty(navigator, 'platform', { value: mac ? 'MacIntel' : 'Win32' });
        }, mac);
        await page.goto(url);
        await page.getByText('Ready', { exact: true }).waitFor();
        const shortcut = page.locator('#shortcut');
        const quitHint = mac ? '⌘W to Quit' : 'Ctrl+W to Quit';
        assert.equal(await shortcut.innerText(), quitHint);
        // Compare the composited screen, including WebGL backgrounds. Ignore
        // the first row because the idle cursor can change with keyboard focus.
        const bounds = await page.locator('.xterm-screen').boundingBox();
        const rowHeight = Math.ceil(bounds.height / await page.evaluate(() => terminal.rows));
        const capture = () => page.screenshot({
            clip: { ...bounds, y: bounds.y + rowHeight, height: bounds.height - rowHeight }
        });
        const blank = await capture();
        await page.locator('#scenario-picker summary').click();
        await page.locator('#scenario').selectOption(scenario);
        await page.locator('#scenario-selection').getByText(scenario, { exact: true }).waitFor();
        await page.getByRole('button', { name: 'Run', exact: true }).click();
        await page.getByText('Running ' + scenario, { exact: true }).waitFor();
        assert.equal(await shortcut.innerText(), 'Esc to Stop');

        await check(page, () => output);
        assert(!(await capture()).equals(blank), 'The scenario must paint visible output before closing');
        if (action === 'Escape') {
            await page.keyboard.press('Escape');
        } else {
            await page.getByRole('button', { name: 'Stop', exact: true }).click();
        }
        await page.waitForFunction(() => !document.querySelector('#run').disabled);
        assert.equal(await shortcut.innerText(), quitHint);
        assert(await page.evaluate(() => {
            const buffer = terminal.buffer.active;
            return buffer.type === 'normal' && buffer.length === terminal.rows
                && Array.from({ length: terminal.rows }, (_, y) => buffer.getLine(y).translateToString(true))
                    .every(line => line === '')
                && !document.querySelector('.kitty-overlay, .kitty-native, .object-replacement')
                && Array.from(document.querySelectorAll('canvas.xterm-image-layer-top, canvas.xterm-image-layer-bottom'))
                    .every(canvas => !canvas.width || !canvas.height ||
                        !canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height).data
                            .some((value, index) => index % 4 === 3 && value));
        }), action + ' should clear the terminal before another scenario starts');
        assert((await capture()).equals(blank), action + ' left pixels on the terminal screen');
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
