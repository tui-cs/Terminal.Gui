import assert from 'node:assert/strict';
import { execFile, spawn } from 'node:child_process';
import { once } from 'node:events';
import { existsSync } from 'node:fs';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { promisify } from 'node:util';
import { chromium } from 'playwright-core';

test('browser terminal preserves grapheme widths and scenario layout', { timeout: 90000 }, async t => {
    const port = process.env.TEST_PORT ?? '5179';
    const server = spawn(process.execPath, [fileURLToPath(new URL('../server.mjs', import.meta.url))], {
        env: { ...process.env, PORT: port },
        stdio: ['ignore', 'pipe', 'inherit'],
        windowsHide: true
    });
    const serverClosed = once(server, 'close');
    let browser;
    try {
        await Promise.race([
            once(server.stdout, 'data'),
            serverClosed.then(([code]) => { throw new Error('Test host exited with code ' + code); })
        ]);
        const executablePath = process.env.BROWSER_EXECUTABLE;
        const channel = !executablePath && process.platform === 'win32' && !existsSync(chromium.executablePath())
            ? 'msedge'
            : undefined;
        browser = await chromium.launch({ executablePath, channel });
        const page = await browser.newPage({ viewport: { width: 1400, height: 900 } });
        page.setDefaultTimeout(10000);
        await page.goto('http://127.0.0.1:' + port);
        await page.getByText('Ready', { exact: true }).waitFor();
        const defaultUnicodeVersion = await page.evaluate(() => terminal.unicode.activeVersion);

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

        await t.test('Markdown Tables keeps Unicode cells and aligned borders through the PTY', async () => {
            await page.locator('#scenario-picker summary').click();
            await page.locator('#scenario').selectOption('Markdown Tables');
            await page.getByRole('button', { name: 'Run', exact: true }).click();
            await page.waitForFunction(() => {
                const buffer = terminal.buffer.active;
                return Array.from({ length: buffer.length }, (_, y) => buffer.getLine(y).translateToString())
                    .some(line => line.includes('👩‍💻'));
            });

            const layout = await page.evaluate(() => {
                const buffer = terminal.buffer.active;
                const row = Array.from({ length: buffer.length }, (_, y) => y)
                    .find(y => buffer.getLine(y).translateToString().includes('👩‍💻'));
                const cells = y => {
                    const line = buffer.getLine(y);
                    return Array.from({ length: line.length }, (_, x) => line.getCell(x));
                };
                const borders = cells => cells.flatMap((cell, x) => cell.getChars() === '│' ? [x] : []);
                const unicodeRow = cells(row);
                return {
                    text: buffer.getLine(row).translateToString().normalize(),
                    widths: unicodeRow.filter(cell => ['界', '👩‍💻'].includes(cell.getChars()))
                        .map(cell => cell.getWidth()),
                    borders: borders(unicodeRow),
                    precedingBorders: borders(cells(row - 1))
                };
            });
            assert.match(layout.text, /界.*Combining é and emoji 👩‍💻/);
            assert.deepEqual(layout.widths, [2, 2]);
            assert.equal(layout.borders.length, 3);
            assert.deepEqual(layout.borders, layout.precedingBorders);
        });

        async function jumpTo(codePoint) {
            const jump = await page.evaluate(() => {
                const buffer = terminal.buffer.active;
                const header = buffer.getLine(buffer.viewportY).translateToString();
                return { x: header.indexOf('Jump To:') + 11, cols: terminal.cols, rows: terminal.rows };
            });
            const screen = await page.locator('.xterm-screen').boundingBox();
            await page.mouse.click(screen.x + (jump.x + 0.5) * screen.width / jump.cols,
                screen.y + 0.5 * screen.height / jump.rows);
            await page.keyboard.press('Home');
            await page.keyboard.press('Shift+End');
            await page.keyboard.type('U+' + codePoint.toString(16));
            await page.keyboard.press('Enter');
        }

        await t.test('switching Character Map ranges keeps glyphs in their columns', async () => {
            await page.getByRole('button', { name: 'Stop', exact: true }).click();
            await page.locator('#scenario-picker summary').click();
            await page.locator('#scenario').selectOption('Character Map');
            await page.getByRole('button', { name: 'Run', exact: true }).click();

            async function selectRange(name) {
                const position = await page.waitForFunction(name => {
                    const buffer = terminal.buffer.active;
                    for (let y = 0; y < terminal.rows; y++) {
                        const line = buffer.getLine(buffer.viewportY + y)?.translateToString();
                        const x = line?.indexOf(name) ?? -1;
                        if (x >= 0 && /^\s+[0-9a-f]{5}\b/.test(line.slice(x + name.length))) {
                            return { x, y, cols: terminal.cols, rows: terminal.rows };
                        }
                    }
                }, name);
                const { x, y, cols, rows } = await position.jsonValue();
                const screen = await page.locator('.xterm-screen').boundingBox();
                await page.mouse.click(screen.x + (x + 0.5) * screen.width / cols, screen.y + (y + 0.5) * screen.height / rows);
            }

            async function checkRow(label, glyphs, width) {
                await page.waitForFunction(label => {
                    const buffer = terminal.buffer.active;
                    return Array.from({ length: terminal.rows }, (_, y) => buffer.getLine(buffer.viewportY + y))
                        .some(line => line?.translateToString().startsWith(label));
                }, label);
                const cells = await page.evaluate(({ label, count }) => {
                    const buffer = terminal.buffer.active;
                    const line = Array.from({ length: terminal.rows }, (_, y) => buffer.getLine(buffer.viewportY + y))
                        .find(line => line?.translateToString().startsWith(label));
                    return Array.from({ length: count }, (_, i) => {
                        const cell = line.getCell(9 + i * 3);
                        return [cell.getChars(), cell.getWidth()];
                    });
                }, { label, count: glyphs.length });
                assert.deepEqual(cells, glyphs.map(glyph => [glyph, width]));
            }

            await selectRange('Arabic');
            await page.keyboard.press('ArrowDown');
            await checkRow('U+00063_', ['ذ', 'ر', 'ز', 'س'], 1);
            if (process.platform === 'win32') {
                for (let i = 0; i < 30; i++) {
                    await page.keyboard.press('ArrowDown');
                    const visible = await page.evaluate(() => {
                        const buffer = terminal.buffer.active;
                        return Array.from({ length: terminal.rows }, (_, y) => buffer.getLine(buffer.viewportY + y))
                            .some(line => line?.translateToString().startsWith('U+00263_'));
                    });
                    if (visible) break;
                    await page.waitForTimeout(120);
                }
            } else {
                // Avoid sending another key while the Unix PTY is still repainting the range table.
                await jumpTo(0x2630);
            }
            await checkRow('U+00263_', ['☰', '☱', '☲', '☳', '☴', '☵', '☶', '☷'], 2);
        });

        const rangeSamples = [
            ['Kannada', 0x0CBC, [' ', 'ಽ', ' ', ' ']],
            ['Lao', 0x0EB2, ['າ', 'ຳ', ' ', ' ']],
            ['Lao', 0x0EBD, ['ຽ', '�', '�']],
            ['Linear B Ideograms', 0x10080, ['𐂀', '𐂁', '𐂂']],
            ['Linear B Ideograms', 0x100CC, ['𐃌', '𐃍', '𐃎']],
            ['Linear B Syllabary', 0x10000, ['𐀀', '𐀁', '𐀂']],
            ['Malayalam', 0x0D4D, [' ', 'ൎ', '൏']],
            ['Sinhala', 0x0DCA, [' ', '�']],
            ['Specials', 0xFFFB, ['F', '\uFFFC', '�']],
            ['Tamil', 0x0BBC, ['�', '�', ' ', ' ']],
            ['Telugu', 0x0C3D, ['ఽ', ' ', ' ']],
            ['Thai', 0x0E32, ['า', 'ำ', ' ', ' ']],
            ['Thai', 0x0E3A, [' ', '�', '�', '�', '�', '฿']],
            ['Tibetan', 0x0F43, ['གྷ', 'ང', 'ཅ']]
        ];
        const paintedSamples = new Map([
            ['Linear B Ideograms', [1, 2]],
            ['Linear B Syllabary', [1, 2]],
            ['Specials', [1, 2]]
        ]);
        const rangeStarts = new Map([
            ['Linear B Ideograms', 'U+10080'],
            ['Linear B Syllabary', 'U+10000'],
            ['Specials', 'U+0fff0']
        ]);

        for (const [range, point, expected] of rangeSamples) {
            await t.test(range + ' keeps glyphs in their columns from U+' + point.toString(16).toUpperCase(), async () => {
                await jumpTo(point);
                const screen = await page.locator('.xterm-screen').boundingBox();

                const label = 'U+' + (point >> 4).toString(16).padStart(5, '0') + '_';
                await page.waitForFunction(({ label, range }) => {
                    const buffer = terminal.buffer.active;
                    const lines = Array.from({ length: terminal.rows }, (_, y) =>
                        buffer.getLine(buffer.viewportY + y)?.translateToString() ?? '');
                    return lines.some(line => line.startsWith(label)) && lines.some(line => line.includes(range));
                }, { label, range });

                const cells = await page.evaluate(({ label, first, count }) => {
                    const buffer = terminal.buffer.active;
                    const row = Array.from({ length: terminal.rows }, (_, y) => buffer.getLine(buffer.viewportY + y))
                        .find(line => line?.translateToString().startsWith(label));
                    return Array.from({ length: count }, (_, i) => {
                        const column = 9 + (first + i) * 3;
                        const glyph = row.getCell(column).getChars().normalize() || ' ';
                        const padding = row.getCell(column + 1).getChars() + row.getCell(column + 2).getChars();
                        return { glyph, padding: padding.trim() };
                    });
                }, { label, first: point % 16, count: expected.length });
                assert.deepEqual(cells, expected.map(glyph => ({ glyph: glyph.normalize(), padding: '' })));
                if (range === 'Specials') await page.locator('.object-replacement').waitFor();

                for (const offset of paintedSamples.get(range) ?? []) {
                    const position = await page.evaluate(label => {
                        const buffer = terminal.buffer.active;
                        const rows = Array.from({ length: terminal.rows }, (_, y) => buffer.getLine(buffer.viewportY + y));
                        return { y: rows.findIndex(line => line?.translateToString().startsWith(label)), rows: terminal.rows, cols: terminal.cols };
                    }, label);
                    const column = 9 + (point % 16 + offset) * 3;
                    const cellWidth = screen.width / position.cols;
                    const cellHeight = screen.height / position.rows;
                    const screenshot = await page.screenshot({
                        scale: 'css',
                        clip: {
                            x: Math.round(screen.x + column * cellWidth),
                            y: Math.round(screen.y + position.y * cellHeight),
                            // Leave space before the next glyph's antialiased edge on Unix.
                            width: Math.round(cellWidth * (process.platform === 'win32' ? 3 : 2.5)),
                            height: Math.round(cellHeight)
                        }
                    });
                    const paintedColumns = await page.evaluate(async ({ png, width }) => {
                        const image = new Image();
                        image.src = 'data:image/png;base64,' + png;
                        await image.decode();
                        const canvas = new OffscreenCanvas(image.width, image.height);
                        const context = canvas.getContext('2d');
                        context.drawImage(image, 0, 0);
                        const { data } = context.getImageData(0, 0, image.width, image.height);
                        const rgb = (x, y) => data.slice((y * image.width + x) * 4, (y * image.width + x) * 4 + 3);
                        const background = rgb(image.width - 1, image.height - 1);
                        const columns = [];
                        for (let x = 0; x < image.width; x++) {
                            for (let y = 2; y < image.height - 2; y++) {
                                if (rgb(x, y).some((value, i) => Math.abs(value - background[i]) > 48)) {
                                    columns.push(Math.floor(x / width));
                                    break;
                                }
                            }
                        }
                        return [...new Set(columns)];
                    }, { png: screenshot.toString('base64'), width: Math.round(cellWidth) });
                    assert.deepEqual(paintedColumns, [0], 'Glyph ink must be visible and stay inside its cell');
                }

                const rangeStart = rangeStarts.get(range);
                if (!rangeStart || point === 0x100CC) return;

                const waitForSelection = (start, selected) => page.waitForFunction(({ start, selected }) => {
                    const buffer = terminal.buffer.active;
                    const header = buffer.getLine(buffer.viewportY)?.translateToString() ?? '';
                    const match = header.match(/Jump To: U\+([0-9a-f]{5})/i);
                    return match && (match[1].toLowerCase() === start.slice(2).toLowerCase()) === selected;
                }, { start, selected });

                // Revisit the range through the right-hand table to cover the rows above its start.
                await page.keyboard.press('Shift+Tab');
                await page.keyboard.press('ArrowDown');
                await waitForSelection(rangeStart, false);
                await page.keyboard.press('ArrowUp');
                await waitForSelection(rangeStart, true);
                if (range === 'Specials') {
                    // Enter the grid and scroll up to the padding row when it starts above the viewport.
                    await page.keyboard.press('Tab');
                    for (let row = 0; row < 6; row++) await page.keyboard.press('ArrowUp');
                }
                await page.waitForFunction(() => {
                    const buffer = terminal.buffer.active;
                    return Array.from({ length: terminal.rows }, (_, y) => buffer.getLine(buffer.viewportY + y))
                        .some(line => line?.translateToString(false, 0, 8) === 'U+00ff9_');
                });

                const katakana = await page.evaluate(() => {
                    const buffer = terminal.buffer.active;
                    const rows = Array.from({ length: terminal.rows }, (_, y) => buffer.getLine(buffer.viewportY + y));
                    const row = rows.find(line => line?.translateToString(false, 0, 8) === 'U+00ff9_');
                    if (!row) return null;
                    return [45, 48, 51, 54].map(x => ({
                        glyph: row.getCell(x).getChars(),
                        padding: (row.getCell(x + 1).getChars() + row.getCell(x + 2).getChars()).trim()
                    }));
                });
                assert.deepEqual(katakana, ['ﾜ', 'ﾝ', 'ﾞ', 'ﾟ'].map(glyph => ({ glyph, padding: '' })));
            });
        }

        await t.test('leaving Character Map restores normal grapheme joining', async () => {
            await page.getByRole('button', { name: 'Stop', exact: true }).click();
            await page.locator('#scenario-picker summary').click();
            await page.locator('#scenario').selectOption('Markdown Tables');
            await page.getByRole('button', { name: 'Run', exact: true }).click();
            await page.getByText('Running Markdown Tables', { exact: true }).waitFor();
            assert.equal(await page.evaluate(() => terminal.unicode.activeVersion), defaultUnicodeVersion);
            assert.doesNotMatch(await page.evaluate(() => terminal.options.fontFamily), /Linear B Cells/);
            await page.locator('.object-replacement').waitFor({ state: 'detached' });
        });

        await t.test('the stop command exits the host with a PTY session open', async () => {
            const denied = await fetch('http://127.0.0.1:' + port + '/shutdown', {
                method: 'POST',
                headers: { Origin: 'http://127.0.0.1:' + port, 'X-Scenario-Runner-Stop': '1' }
            });
            assert.equal(denied.status, 403);
            const stopScript = fileURLToPath(new URL('../stop.mjs', import.meta.url));
            const { stdout } = await promisify(execFile)(process.execPath, [stopScript], {
                env: { ...process.env, PORT: port },
                timeout: 10000
            });
            assert.match(stdout, /Scenario Runner stopped/);
            assert.deepEqual(await serverClosed, [0, null]);
        });
    } finally {
        try {
            await browser?.close();
        } finally {
            server.kill();
            await serverClosed;
        }
    }
});
