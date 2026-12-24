# Terminal.Gui.Web

Embed a Terminal.Gui application in a page you design. The browser component uses xterm.js. The local Node.js host starts a .NET process in a pseudoterminal for each WebSocket connection. The app runs with Terminal.Gui's ANSI driver.

In the Terminal.Gui checkout, start with [WebCustomApp](../Examples/WebCustomApp/README.md) for a single application or [WebScenarioRunner](../Examples/WebScenarioRunner/README.md) for a picker. Both examples install the private development package `@terminal-gui/web` from source. The archive excludes the examples.

## Install in another project

To create a local npm archive, install Node.js 22 or later with npm and run these commands from the Terminal.Gui repository root.

```sh
cd Terminal.Gui.Web
npm pack
```

To use the archive in an existing npm project, copy the generated `.tgz` file into that project's directory and run the following command there.

```sh
npm install ./terminal-gui-web-0.1.0-dev.0.tgz
```

The archive contains the local host, browser component and styles. npm installs xterm.js, its add-ons, node-pty and ws as dependencies. The host checks the macOS PTY helper's execute permission at startup. Platforms without a matching node-pty prebuild require the [native build prerequisites](https://github.com/microsoft/node-pty#dependencies).

Create `index.html`, `app.js` and `server.mjs` together using the snippets below. Build your Terminal.Gui app separately and install its required .NET runtime on the host. The example uses the ANSI driver.

## Embed the terminal

To create a page, include the shared stylesheet and give the terminal element a size. Put padding on a surrounding element so the terminal grid fits.

```html
<link rel="stylesheet" href="/terminal-gui.css">
<div id="terminal" style="height: 60vh"></div>
<script type="module" src="/app.js"></script>
```

The host serves the browser module at `/terminal-gui.js`. To start the default application, add the following to `app.js`.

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
- To stop a session, call `client.disconnect()`. The client clears text, scrollback and graphics before calling `onClose`. Wait for that callback before calling `connect()` again. Each connection starts a fresh process.
- To remove the terminal from a page, call `client.dispose()`. This closes the session and releases rendering resources.
- To inspect the terminal, use `client.connected`, `client.terminal` and `client.imageAddon`.

### Rendering defaults

Every application uses the same renderer with `client.connect()`. The component handles grapheme widths, space-separated glyphs, U+FFFC markers, Kitty overlays and Sixel images automatically. It scales Linear B glyphs when a supported local font is available. The host and app still need to support the selected graphics protocol.

To display images, use the standard Terminal.Gui `ImageView` API and keep the same `client.connect()` call. The renderer supports both Kitty paths that Terminal.Gui emits. It can reuse an uploaded image for multiple cropped placements (`a=t` followed by `a=p`), or display an image in a single command (`a=T`). Without explicit cell dimensions, the latter preserves the image's native pixel size. The **Exact Kitty sizing** checkbox in the Images scenario lets you compare these paths. Web apps need no corresponding setting.

To select a named application, use `client.connect({ params: { app: 'counter' } })`. The selection controls which process starts. It has no effect on rendering.

To upgrade an existing integration, remove calls to `client.prepareLinearBFonts()` and drop the `isolatedCells`, `overlays` and `persistent` options from `connect()`. Keep any `params` used to select the application. The renderer now distinguishes standalone marks after spaces from marks joined to a base character, even across separate writes.

The compatibility code depends on the pinned xterm Unicode and image add-ons. To diagnose a rendering issue, check the terminal output first, then reproduce it with the shared renderer in [the package tests](test/renderer.test.mjs). To verify a fix, run the package tests below and the [WebScenarioRunner browser tests](../Examples/WebScenarioRunner/README.md#run-the-browser-tests).

## Configure the local host

To select the app, set the DLL path and any fixed arguments in `server.mjs`. Replace the sample path with the path to your built app.

```js
import { fileURLToPath } from 'node:url';
import { startTerminalHost } from '@terminal-gui/web';

const dll = fileURLToPath(new URL('./bin/Debug/net10.0/MyApp.dll', import.meta.url));
startTerminalHost({
    entry: import.meta.url,
    applications: new Map([['', [dll]]])
});
```

To start the host, run `node server.mjs` and open [the local page](http://127.0.0.1:5178). The host serves the project's `index.html` and `app.js` alongside the terminal modules and styles. The host defaults to port 5178. To override it, set `PORT` or pass `port`. To set the .NET process working directory, pass `cwd`.

The empty map key selects the default application. To offer multiple apps, add named entries with fixed argument arrays. The browser selects a key through the `app` query parameter. [WebScenarioRunner](../Examples/WebScenarioRunner/server.mjs) shows how to change the selector and serve a JSON list.

**Local use only.** Run the host as a dedicated process on IPv4 loopback. Each launched app inherits the host user's environment and filesystem access. Separate processes provide independent UI state without sandboxing. Keep this development host off public networks.

## Develop and test the package

Both example projects use `file:../../Terminal.Gui.Web` and set `install-links=true` in their project-local `.npmrc`. This installs a copy of the package with its dependencies. To pick up changes to the shared source, stop the example, run `npm ci` in its directory and restart it. To update dependency versions, regenerate both example lockfiles with `npm install --package-lock-only`.

To test the package from the repository root, run these commands with the .NET 10 SDK and Node.js 22 or later.

```sh
dotnet build Examples/WebCustomApp
cd Examples/WebCustomApp
npm ci
npx playwright-core install chromium
cd ../../Terminal.Gui.Web
npm test
```

The package test installs the archive in a temporary npm project with nested dependencies. It runs the counter session test against the built .NET app, then exercises the default renderer with a simulated WebSocket. The renderer tests check glyph boundaries, native and cell-sized Kitty images across text repaints and deletion, and the pixels of a Sixel image alongside a Kitty placement.

The test host uses port 5181 by default. To run these tests alongside WebCustomApp's own tests, set `TEST_PORT` to a different free port.
