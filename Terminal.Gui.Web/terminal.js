import './xterm.js';
import './fit.js';
import './unicode-graphemes.js';
import './webgl.js';
import './image.js';

let fontId = 0;

// Each mount owns its xterm instance, graphics layers and WebSocket.
export function createTerminalGui(host, { endpoint = '/session', onOpen, onClose, ...options } = {}) {
    const systemFonts = options.fontFamily ?? 'monospace, "Segoe UI Emoji", "Apple Color Emoji", "Noto Color Emoji"';
    const linearBFontFamily = 'Linear B Cells ' + ++fontId;
    const terminal = new Terminal({
        fontFamily: systemFonts,
        rescaleOverlappingGlyphs: true,
        scrollback: 1000,
        ...options,
        allowProposedApi: true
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
    const graphemeProvider = unicodeProviders.get(unicode.activeVersion);
    // xterm stores width and join in the low three bits and the provider state
    // in the next 24. Carry a space boundary across writes without mutable state.
    const spaceBoundary = 1 << 27;
    unicode.register({
        version: 'terminal-gui',
        wcwidth: codePoint => graphemeProvider.wcwidth(codePoint),
        charProperties(codePoint, preceding) {
            // Keep column separators independent of preceding prepend marks.
            if (codePoint === 0x20) return graphemeProvider.charProperties(codePoint, 0) | spaceBoundary;
            // SARA AM and halfwidth voicing marks join a base, but not a spacer.
            const afterSpace = (preceding & spaceBoundary) !== 0;
            const spacingMark = codePoint === 0x0E33 || codePoint === 0x0EB3
                || codePoint === 0xFF9E || codePoint === 0xFF9F;
            const previous = afterSpace && spacingMark ? 0 : preceding & ~spaceBoundary;
            return graphemeProvider.charProperties(codePoint, previous);
        }
    });
    unicode.activeVersion = 'terminal-gui';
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
    const imageAddon = new ImageAddon.ImageAddon({ sixelSupport: true, kittySupport: true });
    terminal.loadAddon(imageAddon);

    const kittyPlacements = new Map();
    const overlayCanvases = new Map();

    const supportsKitty = enableKittyPlacements(imageAddon);

    function clearOverlays() {
        for (const canvas of overlayCanvases.values()) canvas.remove();
        overlayCanvases.clear();
    }

    function enableKittyPlacements(addon) {
        // The pinned add-on treats both d=i and d=I as deleting the uploaded image.
        // Terminal.Gui uses d=i to clear placements before reusing the upload.
        const handler = addon._handlers?.get('kitty');
        const storage = handler?._kittyStorage;
        if (typeof storage?._storage?.render !== 'function' || !storage._storage._images
            || !storage._storageIdToKittyId || typeof handler._handleDelete !== 'function'
            || typeof handler._handlePlacement !== 'function'
            || typeof handler._displayImage !== 'function' || typeof handler._createBitmap !== 'function') return false;

        // Keep transparent raw RGBA frames on a separate canvas. The add-on's
        // cell storage would replace underlying tiles even under transparent pixels.
        const displayImage = handler._displayImage.bind(handler);
        handler._displayImage = async (image, command) => {
            // With neither c nor r the sender has already scaled to exact pixels.
            // Rounding up to whole cells would stretch partial-cell edges.
            const nativeSize = !command.columns && !command.rows;
            const foreground = command.zIndex === 1;
            if (command.action !== 'T' || command.format !== 32
                || command.cursorMovement !== 1 || (!foreground && command.zIndex !== -1)
                || (!nativeSize && (!command.columns || !command.rows))) {
                return displayImage(image, command);
            }

            const { cursorX, cursorY } = terminal.buffer.active;
            const socket = session;
            let bitmap;
            try {
                bitmap = await handler._createBitmap(image);
                if (session !== socket || socket?.readyState !== WebSocket.OPEN) return true;
                const key = command.id + ':' + (command.placementId ?? 0);
                let canvas = overlayCanvases.get(key);
                if (!canvas) {
                    canvas = document.createElement('canvas');
                    canvas.setAttribute('aria-hidden', 'true');
                    Object.assign(canvas.style, { position: 'absolute', pointerEvents: 'none' });
                    screen.append(canvas);
                    overlayCanvases.set(key, canvas);
                }
                canvas.className = nativeSize && !foreground ? 'kitty-native' : 'kitty-overlay';
                canvas.style.zIndex = foreground ? '5' : '4';
                canvas.style.left = cursorX / terminal.cols * 100 + '%';
                canvas.style.top = cursorY / terminal.rows * 100 + '%';
                canvas.style.width = nativeSize ? 'auto' : command.columns / terminal.cols * 100 + '%';
                canvas.style.height = nativeSize ? 'auto' : command.rows / terminal.rows * 100 + '%';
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
        // Text updates can overwrite image cells before the asynchronous Kitty put
        // restores its tiles. Keep the last complete image layer across text repaints.
        const render = storage._storage.render.bind(storage._storage);
        let placementsChanged = false;
        function invalidatePlacements() {
            placementsChanged = true;
        }
        terminal.onResize(invalidatePlacements);
        terminal.buffer.onBufferChange(invalidatePlacements);
        storage._storage.render = range => {
            // Sixel shares this store and must still follow normal cell repaints.
            if (!placements.size || storage._storage._images.size !== storage._storageIdToKittyId.size) {
                return render(range);
            }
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
                for (const [key, canvas] of overlayCanvases) {
                    const [id, placementId] = key.split(':').map(Number);
                    if (id !== command.id || (command.placementId && placementId !== command.placementId)) continue;
                    canvas.remove();
                    overlayCanvases.delete(key);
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
    // Chromium paints no glyph for U+FFFC. Mark each visible cell without
    // altering the text that users select and copy. Only scan repainted rows.
    const markers = new Map();
    terminal.onRender(({ start, end }) => {
        const buffer = terminal.buffer.active;
        for (const [row, elements] of markers) {
            if (row < terminal.rows && (row < start || row > end)) continue;
            for (const element of elements) element.remove();
            markers.delete(row);
        }
        for (let row = start; row <= end; row++) {
            const line = buffer.getLine(buffer.viewportY + row);
            if (!line?.translateToString().includes('\uFFFC')) continue;
            const elements = [];
            for (let col = 0; col < terminal.cols; col++) {
                if (line.getCell(col)?.getChars() !== '\uFFFC') continue;
                const marker = document.createElement('span');
                marker.className = 'object-replacement';
                marker.setAttribute('aria-hidden', 'true');
                marker.style.left = col / terminal.cols * 100 + '%';
                marker.style.top = row / terminal.rows * 100 + '%';
                marker.style.width = 100 / terminal.cols + '%';
                marker.style.height = 100 / terminal.rows + '%';
                screen.append(marker);
                elements.push(marker);
            }
            markers.set(row, elements);
        }
    });

    function send(message) {
        if (session?.readyState === WebSocket.OPEN) session.send(JSON.stringify(message));
    }

    const observer = new ResizeObserver(() => fit.fit());
    observer.observe(host);
    terminal.onResize(size => send(size));
    terminal.onData(input => send({ input }));

    async function prepareLinearBFonts() {
        const source = 'local("NotoSansLinearB-Regular"), local("Noto Sans Linear B Regular"), '
            + 'local("Sans Serif Collection"), local("Apple Symbols")';
        const probe = new FontFace(linearBFontFamily + ' Measurement', source);
        await probe.load();
        document.fonts.add(probe);

        const size = terminal.options.fontSize + 'px ';
        const context = document.createElement('canvas').getContext('2d');
        context.font = size + systemFonts;
        const cellWidth = Math.floor(context.measureText('W').width) - 1;
        context.font = size + '"' + probe.family + '"';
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
        if (disposed) return;
        fontStyles?.remove();
        document.head.append(styles);
        fontStyles = styles;
        await document.fonts.load(size + '"' + linearBFontFamily + '"', characters.join(''));
    }

    let disposed = false;
    let fontStyles;

    // Load only the Linear B ranges. Other characters keep the app's font stack.
    prepareLinearBFonts().then(() => {
        if (!disposed) terminal.options.fontFamily = '"' + linearBFontFamily + '", ' + systemFonts;
    }).catch(() => { /* Keep system fonts when no supported local face exists. */ });

    function resetDisplay() {
        kittyPlacements.clear();
        clearOverlays();
        for (const elements of markers.values()) {
            for (const element of elements) element.remove();
        }
        markers.clear();
        imageAddon.reset();
        terminal.reset();
        // The pinned WebGL add-on clears its cell model on reset, but only
        // rebuilds background rectangles when a cell changes. An empty buffer
        // already matches the cleared model, leaving the old colors on screen.
        const renderer = webgl._renderer;
        if (renderer?._model) {
            renderer._rectangleRenderer?.value?.updateBackgrounds?.(renderer._model);
        }
    }

    function connect({ params } = {}) {
        if (disposed || session) throw new Error('Terminal is disposed or already connected');
        resetDisplay();
        fit.fit();
        const url = new URL(endpoint, location.href);
        url.protocol = url.protocol === 'https:' || url.protocol === 'wss:' ? 'wss:' : 'ws:';
        for (const [key, value] of new URLSearchParams(params)) url.searchParams.set(key, value);
        url.searchParams.set('cols', terminal.cols);
        url.searchParams.set('rows', terminal.rows);
        if (supportsKitty) url.searchParams.set('kitty', '1');
        const socket = new WebSocket(url);
        session = socket;
        socket.addEventListener('open', () => {
            if (disposed) return;
            send({ cols: terminal.cols, rows: terminal.rows });
            terminal.focus();
            onOpen?.();
        });
        socket.addEventListener('message', event => {
            if (disposed) return;
            terminal.write(event.data, () => {
                if (socket.readyState === WebSocket.OPEN) {
                    socket.send(JSON.stringify({ outputConsumed: event.data.length }));
                }
            });
        });
        socket.addEventListener('close', event => {
            if (disposed) return;
            // Drain queued PTY writes before clearing, so late output cannot
            // repaint the stopped session or leak into the next connection.
            terminal.write('', () => {
                if (disposed) return;
                resetDisplay();
                session = undefined;
                onClose?.(event);
            });
        });
    }

    function disconnect() {
        session?.close(1000);
    }

    function dispose() {
        if (disposed) return;
        disposed = true;
        disconnect();
        observer.disconnect();
        clearOverlays();
        fontStyles?.remove();
        terminal.dispose();
    }

    return {
        terminal, imageAddon, connect, disconnect, dispose,
        get connected() { return session?.readyState === WebSocket.OPEN; }
    };
}
