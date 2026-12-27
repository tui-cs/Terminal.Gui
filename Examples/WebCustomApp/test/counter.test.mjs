// Codex - GPT-6
import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { once } from 'node:events';
import { existsSync } from 'node:fs';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright-core';

test('embedded counters resize, isolate sessions and restart with fresh state', { timeout: 60000 }, async t => {
    const port = process.env.TEST_PORT ?? '5181';
    const url = 'http://127.0.0.1:' + port;
    const server = spawn(process.execPath, [fileURLToPath(new URL('../server.mjs', import.meta.url))], {
        env: { ...process.env, PORT: port },
        stdio: ['ignore', 'pipe', 'inherit']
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
    assert.equal((await fetch(url + '/scenarios')).status, 404);
    const executablePath = process.env.BROWSER_EXECUTABLE;
    const channel = !executablePath && process.platform === 'win32' && !existsSync(chromium.executablePath())
        ? 'msedge' : undefined;
    const browser = await chromium.launch({ executablePath, channel });
    t.after(() => browser.close());

    async function openCounter() {
        const page = await browser.newPage();
        page.setDefaultTimeout(15000);
        await page.goto(url);
        await page.getByText('Connected', { exact: true }).waitFor();
        await waitForCount(page, 0);
        return page;
    }

    async function waitForCount(page, count) {
        await page.waitForFunction(async value => {
            const { terminal } = (await import('/app.js')).counter;
            const buffer = terminal.buffer.active;
            return Array.from({ length: terminal.rows }, (_, y) =>
                buffer.getLine(buffer.viewportY + y)?.translateToString()).some(line => line?.includes('Count: ' + value));
        }, count);
    }

    async function assertFits(page) {
        const host = await page.locator('#counter').boundingBox();
        const screen = await page.locator('.xterm-screen').boundingBox();
        assert(screen.width > 0 && screen.width <= host.width);
        assert(screen.height > 0 && screen.height <= host.height);
    }

    const first = await openCounter();
    await assertFits(first);
    await first.keyboard.press('Space');
    await waitForCount(first, 1);
    const second = await openCounter();
    await waitForCount(first, 1);
    const cols = await first.evaluate(async () => (await import('/app.js')).counter.terminal.cols);
    await first.setViewportSize({ width: 520, height: 600 });
    await first.waitForFunction(async previous => (await import('/app.js')).counter.terminal.cols < previous, cols);
    await waitForCount(first, 1);
    await assertFits(first);
    await first.getByRole('button', { name: 'Disconnect' }).click();
    await first.getByRole('button', { name: 'New session' }).waitFor();
    assert(await first.evaluate(async () => {
        const { terminal } = (await import('/app.js')).counter;
        const buffer = terminal.buffer.active;
        return buffer.type === 'normal' && buffer.length === terminal.rows
            && Array.from({ length: terminal.rows }, (_, y) => buffer.getLine(y).translateToString(true))
                .every(line => line === '');
    }), 'Disconnect should clear the counter before a new session starts');
    await first.getByRole('button', { name: 'New session' }).click();
    await waitForCount(first, 0);
    await second.keyboard.press('Space');
    await waitForCount(second, 1);
    await first.evaluate(async () => (await import('/app.js')).counter.dispose());
    assert.equal(await first.locator('.xterm').count(), 0);
});
