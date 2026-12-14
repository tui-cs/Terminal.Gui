const host = document.querySelector('#terminal');
const picker = document.querySelector('#scenario');
const pickerMenu = document.querySelector('#scenario-picker');
const pickerSummary = pickerMenu.querySelector('summary');
const pickerSelection = document.querySelector('#scenario-selection');
const run = document.querySelector('#run');
const stop = document.querySelector('#stop');
const status = document.querySelector('#status');
const systemFonts = 'monospace, "Segoe UI Emoji", "Apple Color Emoji", "Noto Color Emoji"';
const linearBFontFamily = 'Linear B Cells';
const terminal = new Terminal({
    allowProposedApi: true,
    fontFamily: systemFonts,
    rescaleOverlappingGlyphs: true,
    scrollback: 1000
});
const fit = new FitAddon.FitAddon();
const unicode = terminal.unicode;
const graphemes = new UnicodeGraphemesAddon.UnicodeGraphemesAddon();
const unicodeProviders = new Map();
terminal.loadAddon({
    activate() {
        graphemes.activate({
            unicode: {
                register(provider) {
                    unicode.register(provider);
                    unicodeProviders.set(provider.version, provider);
                },
                get activeVersion() { return unicode.activeVersion; },
                set activeVersion(version) { unicode.activeVersion = version; }
            }
        });
    },
    dispose() { graphemes.dispose(); }
});
const defaultUnicodeVersion = unicode.activeVersion;
const graphemeProvider = unicodeProviders.get(defaultUnicodeVersion);
const characterMapUnicodeVersion = 'character-map';
unicode.register({
    version: characterMapUnicodeVersion,
    wcwidth: codePoint => graphemeProvider.wcwidth(codePoint),
    charProperties(codePoint, preceding) {
        // Character Map prints isolated scalars in columns separated by spaces.
        // Keep DOT REPH from consuming its following space, and SARA AM and
        // the halfwidth Katakana voicing marks from consuming the preceding one.
        const startsCell = codePoint === 0x20 || codePoint === 0x0E33 || codePoint === 0x0EB3
            || codePoint === 0xFF9E || codePoint === 0xFF9F;
        return graphemeProvider.charProperties(codePoint, startsCell ? 0 : preceding);
    }
});
terminal.loadAddon(fit);
terminal.open(host);

// Position each glyph on the cell grid, even when it comes from a proportional fallback font.
const webgl = new WebglAddon.WebglAddon();
try {
    terminal.loadAddon(webgl);
    webgl.onContextLoss(() => webgl.dispose());
} catch {
    // Keep xterm.js's DOM renderer when WebGL is unavailable.
    webgl.dispose();
}

let session;
let imageAddon;
let supportsKitty = false;
const kittyPlacements = new Map();
const kittyFirePlacements = new Map();

function clearKittyFire() {
    for (const canvas of kittyFirePlacements.values()) canvas.remove();
    kittyFirePlacements.clear();
}

function enableKittyPlacements(addon) {
    // The pinned add-on treats both d=i and d=I as deleting the uploaded image.
    // Terminal.Gui uses d=i to clear placements before reusing the upload.
    const handler = addon._handlers?.get('kitty');
    const storage = handler?._kittyStorage;
    if (typeof storage?._storage?.render !== 'function' || typeof handler._handleDelete !== 'function'
        || typeof handler._handlePlacement !== 'function'
        || typeof handler._displayImage !== 'function' || typeof handler._createBitmap !== 'function') return false;

    // Images and Mandelbrot send fire as raw transmit-and-display frames. The add-on's
    // cell storage would replace the test card's tiles even under transparent pixels.
    const displayImage = handler._displayImage.bind(handler);
    handler._displayImage = async (image, command) => {
        if (!['Images', 'Mandelbrot'].includes(picker.value) || command.action !== 'T' || command.format !== 32
            || command.cursorMovement !== 1 || command.zIndex !== -1 || !command.columns || !command.rows) {
            return displayImage(image, command);
        }

        const { cursorX, cursorY } = terminal.buffer.active;
        const socket = session;
        let bitmap;
        try {
            bitmap = await handler._createBitmap(image);
            if (session !== socket || socket?.readyState !== WebSocket.OPEN) return true;
            const key = command.id + ':' + (command.placementId ?? 0);
            let canvas = kittyFirePlacements.get(key);
            if (!canvas) {
                canvas = document.createElement('canvas');
                canvas.className = 'kitty-fire-layer';
                canvas.setAttribute('aria-hidden', 'true');
                Object.assign(canvas.style, { position: 'absolute', pointerEvents: 'none', zIndex: '4' });
                screen.append(canvas);
                kittyFirePlacements.set(key, canvas);
            }
            canvas.style.left = cursorX / terminal.cols * 100 + '%';
            canvas.style.top = cursorY / terminal.rows * 100 + '%';
            canvas.style.width = command.columns / terminal.cols * 100 + '%';
            canvas.style.height = command.rows / terminal.rows * 100 + '%';
            canvas.width = bitmap.width;
            canvas.height = bitmap.height;
            canvas.getContext('2d').drawImage(bitmap, 0, 0);
            return true;
        } catch {
            return false;
        } finally {
            bitmap?.close();
        }
    };

    const placements = kittyPlacements;
    // Fire redraws blank cells under the card before the asynchronous Kitty put
    // restores its tiles. Keep the last complete image layer across text repaints.
    const render = storage._storage.render.bind(storage._storage);
    let placementsChanged = false;
    function invalidatePlacements() {
        placementsChanged = true;
    }
    terminal.onResize(invalidatePlacements);
    terminal.buffer.onBufferChange(invalidatePlacements);
    storage._storage.render = range => {
        if (picker.value !== 'Images' || !placements.size) return render(range);
        if (!placementsChanged) return;
        placementsChanged = false;
        return render({ start: 0, end: terminal.rows - 1 });
    };

    function removePlacement(imageId, placementIds, placementId) {
        const storageId = placementIds?.get(placementId);
        if (storageId === undefined) return;
        placementIds.delete(placementId);
        if (placementIds.size === 0) placements.delete(imageId);

        // Unlink the placement first so the add-on's eviction callback keeps the upload.
        storage._storageIdToKittyId.delete(storageId);
        if (storage.kittyIdToStorageId.get(imageId) === storageId) storage._kittyIdToStorageId.delete(imageId);
        storage._storage.deleteImage(storageId);
    }

    const deleteImage = handler._handleDelete.bind(handler);
    handler._handleDelete = command => {
        const placementIds = placements.get(command.id);
        if (command.deleteSelector === 'i' || command.deleteSelector === 'I') {
            if (placementIds) {
                invalidatePlacements();
                terminal.refresh(0, terminal.rows - 1);
            }
            for (const [key, canvas] of kittyFirePlacements) {
                const [id, placementId] = key.split(':').map(Number);
                if (id !== command.id || (command.placementId && placementId !== command.placementId)) continue;
                canvas.remove();
                kittyFirePlacements.delete(key);
            }
        }
        if (command.deleteSelector === 'i') {
            if (command.placementId) {
                removePlacement(command.id, placementIds, command.placementId);
            } else {
                for (const id of placementIds?.keys() ?? []) removePlacement(command.id, placementIds, id);
            }
            return true;
        }
        if (command.deleteSelector === 'I') {
            for (const id of placementIds?.keys() ?? []) removePlacement(command.id, placementIds, id);
        }
        return deleteImage(command);
    };
    const placeImage = handler._handlePlacement.bind(handler);
    // Terminal.Gui already clips these placements around overlapping views.
    // Draw the visible slices above xterm.js's opaque text background.
    handler._handlePlacement = async command => {
        const previous = storage.kittyIdToStorageId.get(command.id);
        const handled = await placeImage({ ...command, zIndex: Math.max(0, command.zIndex ?? 0) });
        const storageId = storage.kittyIdToStorageId.get(command.id);
        if (storageId !== undefined && storageId !== previous) {
            const placementId = command.placementId ?? 0;
            removePlacement(command.id, placements.get(command.id), placementId);
            if (!placements.has(command.id)) placements.set(command.id, new Map());
            placements.get(command.id).set(placementId, storageId);
            invalidatePlacements();
        }
        // With C=1, placement restores the cursor and can leave the image rows outside the dirty range.
        terminal.refresh(0, terminal.rows - 1);
        return handled;
    };
    return true;
}
const screen = host.querySelector('.xterm-screen');
const objectReplacement = document.createElement('span');
objectReplacement.className = 'object-replacement';
objectReplacement.setAttribute('aria-hidden', 'true');

terminal.onRender(() => {
    let position;
    if (unicode.activeVersion === characterMapUnicodeVersion) {
        const buffer = terminal.buffer.active;
        for (let y = buffer.viewportY; y < buffer.viewportY + terminal.rows; y++) {
            const line = buffer.getLine(y);
            if (line?.translateToString(false, 0, 8) !== 'U+00fff_') continue;
            for (let x = 0; x < line.length; x++) {
                if (line.getCell(x).getChars() === '\uFFFC') {
                    position = { x, y: y - buffer.viewportY };
                    break;
                }
            }
            break;
        }
    }

    if (!position) {
        objectReplacement.remove();
        return;
    }

    // Chromium treats U+FFFC as an inline object and paints no glyph, even with a font outline.
    // Draw its visible marker over the cell while preserving the original character in the buffer.
    const width = screen.clientWidth / terminal.cols;
    const height = screen.clientHeight / terminal.rows;
    objectReplacement.style.left = position.x * width + 'px';
    objectReplacement.style.top = position.y * height + 'px';
    objectReplacement.style.width = width + 'px';
    objectReplacement.style.height = height + 'px';
    if (!objectReplacement.isConnected) screen.append(objectReplacement);
});

function send(message) {
    if (session?.readyState === WebSocket.OPEN) session.send(JSON.stringify(message));
}

new ResizeObserver(() => fit.fit()).observe(host);
terminal.onResize(size => send(size));
terminal.onData(input => send({ input }));

function updatePicker() {
    pickerSelection.textContent = picker.value || 'Choose scenario';
    pickerSummary.setAttribute('aria-disabled', String(picker.disabled));
}

pickerSummary.addEventListener('click', event => {
    if (picker.disabled) event.preventDefault();
});
pickerMenu.addEventListener('toggle', () => {
    if (pickerMenu.open) picker.focus();
});
picker.addEventListener('change', updatePicker);
picker.addEventListener('click', event => {
    if (!(event.target instanceof HTMLOptionElement)) return;
    pickerMenu.open = false;
    pickerSummary.focus();
});
picker.addEventListener('keydown', event => {
    if (event.key !== 'Enter' && event.key !== 'Escape') return;
    event.preventDefault();
    pickerMenu.open = false;
    pickerSummary.focus();
});

document.querySelector('form').addEventListener('submit', event => {
    event.preventDefault();
    if (session || !picker.value) return;

    kittyPlacements.clear();
    clearKittyFire();
    terminal.reset();
    const characterMap = picker.value === 'Character Map';
    unicode.activeVersion = characterMap ? characterMapUnicodeVersion : defaultUnicodeVersion;
    terminal.options.fontFamily = characterMap ? '"' + linearBFontFamily + '", ' + systemFonts : systemFonts;
    fit.fit();
    const url = new URL('/session', location.href);
    url.protocol = 'ws:';
    url.search = new URLSearchParams({ scenario: picker.value, cols: terminal.cols, rows: terminal.rows });
    if (supportsKitty) url.searchParams.set('kitty', '1');
    const socket = new WebSocket(url);
    session = socket;
    pickerMenu.open = false;
    picker.disabled = true;
    updatePicker();
    run.disabled = true;
    stop.disabled = false;
    status.textContent = 'Starting ' + picker.value + '…';
    socket.addEventListener('open', () => {
        status.textContent = 'Running ' + picker.value;
        send({ cols: terminal.cols, rows: terminal.rows });
        terminal.focus();
    });
    socket.addEventListener('message', event => {
        terminal.write(event.data, () => {
            if (socket.readyState === WebSocket.OPEN) {
                socket.send(JSON.stringify({ outputConsumed: event.data.length }));
            }
        });
    });
    socket.addEventListener('close', event => {
        clearKittyFire();
        const returnFocus = document.activeElement === stop || terminal.element.contains(document.activeElement);
        session = undefined;
        picker.disabled = false;
        updatePicker();
        run.disabled = false;
        stop.disabled = true;
        status.textContent = event.reason || (event.code === 1000 ? 'Scenario stopped.' : 'Connection closed.');
        if (returnFocus) run.focus();
    });
});

stop.addEventListener('click', () => {
    session.close(1000);
});

async function prepareLinearBFonts() {
    const source = 'local("NotoSansLinearB-Regular"), local("Noto Sans Linear B Regular"), '
        + 'local("Sans Serif Collection"), local("Apple Symbols")';
    const probe = new FontFace('Linear B Measurement', source);
    await probe.load();
    document.fonts.add(probe);

    const size = terminal.options.fontSize + 'px ';
    const context = document.createElement('canvas').getContext('2d');
    context.font = size + systemFonts;
    const cellWidth = Math.floor(context.measureText('W').width) - 1;
    context.font = size + '"Linear B Measurement"';
    const rangesByScale = new Map();
    const characters = [];
    for (let point = 0x10000; point <= 0x100FF; point++) {
        const character = String.fromCodePoint(point);
        const metrics = context.measureText(character);
        const width = Math.max(metrics.width, metrics.actualBoundingBoxRight);
        const scale = Math.min(100, Math.floor(cellWidth * 20 / width) * 5);
        if (!rangesByScale.has(scale)) rangesByScale.set(scale, []);
        rangesByScale.get(scale).push('U+' + point.toString(16));
        characters.push(character);
    }

    document.fonts.delete(probe);
    // Group similarly sized glyphs into face rules while keeping their original code points.
    const styles = document.createElement('style');
    styles.textContent = [...rangesByScale].map(([scale, ranges]) =>
        '@font-face { font-family: "' + linearBFontFamily + '"; src: ' + source
        + '; size-adjust: ' + scale + '%; unicode-range: ' + ranges.join(',') + '; }'
    ).join('\n');
    document.head.append(styles);
    await document.fonts.load(size + '"' + linearBFontFamily + '"', characters.join(''));
}

async function loadScenarios() {
    // Load the local face before xterm.js can cache fallback measurements.
    await prepareLinearBFonts().catch(() => {});
    try {
        const response = await fetch('/scenarios');
        if (!response.ok) throw new Error('HTTP ' + response.status);
        if (response.headers.get('X-Scenario-Runner-Sixel') === '1') {
            imageAddon = new ImageAddon.ImageAddon({ sixelSupport: true, kittySupport: true });
            terminal.loadAddon(imageAddon);
            supportsKitty = enableKittyPlacements(imageAddon);
        }
        const scenarios = await response.json();
        for (const { name, description } of scenarios) {
            const option = new Option(name, name);
            option.title = description;
            picker.add(option);
        }
        if (picker.length) picker.selectedIndex = 0;
        picker.disabled = !picker.length;
        updatePicker();
        run.disabled = !picker.length;
        status.textContent = picker.length ? 'Ready' : 'No scenarios available.';
    } catch (error) {
        status.textContent = 'Unable to load scenarios (' + error.message + ').';
    }
}

loadScenarios();
