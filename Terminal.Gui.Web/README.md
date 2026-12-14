# Terminal.Gui.Web

Embed a Terminal.Gui application in a page you design. The browser component uses xterm.js. The local Node.js host starts a .NET process in a pseudoterminal for each WebSocket connection. The app runs with Terminal.Gui's ANSI driver.

Start with [WebCustomApp](../Examples/WebCustomApp/README.md) for a single application or [WebScenarioRunner](../Examples/WebScenarioRunner/README.md) for a picker. Both examples consume these source files directly. The modules have no published npm package yet.

## Embed the terminal

To create a page, include the shared stylesheet and give the terminal element a size. Put padding on a surrounding element so the terminal grid fits.

```html
<link rel="stylesheet" href="/terminal-gui.css">
<div id="terminal" style="height: 60vh"></div>
<script type="module" src="/app.js"></script>
```

To start the default application, add the following to `app.js`.

```js
import { createTerminalGui } from './terminal-gui.js';

const client = createTerminalGui(document.querySelector('#terminal'), {
    fontSize: 16,
    onOpen() { console.log('Connected'); },
    onClose(event) { console.log(event.code, event.reason); }
});
client.connect();
```

Each mount owns its xterm instance, resize observer and connection. The component forwards keyboard and mouse input, resizes the PTY and acknowledges output after xterm processes it. It uses WebGL where available and falls back to the DOM renderer.

- To style the terminal, pass xterm options such as `fontFamily`, `fontSize` and `theme`. The `endpoint` defaults to `/session`.
- To stop a session, call `client.disconnect()`. Wait for `onClose` before calling `connect()` again. Each connection starts a fresh process.
- To remove the terminal from a page, call `client.dispose()`. This closes the session and releases rendering resources.
- To inspect the terminal, use `client.connected`, `client.terminal` and `client.imageAddon`.

### Optional session settings

Pass these options to `connect()`. Ordinary applications can use the defaults.

| Option | Purpose |
| --- | --- |
| `params` | Select a configured application, for example `{ app: 'counter' }`. |
| `isolatedCells` | Preserve cell boundaries in grids of individual Unicode characters. For Linear B glyphs, call `await client.prepareLinearBFonts()` before connecting if a supported local font is available. |
| `overlays` | Draw transparent raw Kitty RGBA frames on separate canvases above existing images. |
| `persistent` | Keep Kitty placements visible during text repaints until the placement changes or is deleted. |

The image compatibility code uses internals of the pinned xterm image add-on. To verify dependency updates, run the Unicode and raster tests in WebScenarioRunner and the session test in WebCustomApp.

## Configure the local host

To embed a different .NET app, copy the [WebCustomApp](../Examples/WebCustomApp/) web files and npm manifests into a sibling example directory. In `server.mjs`, set the DLL path and any fixed arguments on the server.

```js
import { fileURLToPath } from 'node:url';
import { startTerminalHost } from '../../Terminal.Gui.Web/host.mjs';

const dll = fileURLToPath(new URL('./bin/Debug/net10.0/MyApp.dll', import.meta.url));
startTerminalHost({
    entry: import.meta.url,
    applications: new Map([['', [dll]]])
});
```

Run `npm ci` in the embedding project. The host resolves its Node dependencies there and serves the project's `index.html` and `app.js` alongside the terminal modules and styles. The host defaults to port 5178. To override it, set `PORT` or pass `port`. To set the .NET process working directory, pass `cwd`.

The empty map key selects the default application. To offer multiple apps, add named entries with fixed argument arrays. The browser selects a key through the `app` query parameter. [WebScenarioRunner](../Examples/WebScenarioRunner/server.mjs) shows how to change the selector and serve a JSON list.

**Local use only.** Run the host as a dedicated process on IPv4 loopback. Each launched app inherits the host user's environment and filesystem access. Separate processes provide independent UI state without sandboxing. Keep this development host off public networks.
