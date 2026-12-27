# WebCustomApp

This example embeds a C# counter in a custom HTML page using [Terminal.Gui.Web](../../Terminal.Gui.Web/README.md). The web page controls the connection. The .NET app owns the counter, buttons and keyboard handling.

![The Terminal.Gui counter embedded in a browser with a Disconnect button](browser.png)

## Run locally

Install Node.js 22 or later with npm and a .NET SDK compatible with [global.json](../../global.json). From the repository root, run these commands.

```sh
dotnet build Examples/WebCustomApp
cd Examples/WebCustomApp
npm ci
npm start
```

This example installs a local copy of [@terminal-gui/web](../../Terminal.Gui.Web/README.md). To pick up changes in `Terminal.Gui.Web`, stop the host, run `npm ci` again in this directory and restart it.

Open [the counter](http://127.0.0.1:5177). Click **Increment** or **Reset**, or use Tab and Space. To start over, click **Disconnect** and then **New session**. Open a second tab to try an independent counter. To stop the host, press Ctrl+C.

To run the same application directly in your terminal, run `dotnet run --project Examples/WebCustomApp` from the repository root.

![Incrementing and resetting the same counter in a native terminal](counter.gif)

## Customize the example

- [index.html](index.html) defines the page and styles.
- [app.js](app.js) mounts the terminal and connects the HTML controls.
- [server.mjs](server.mjs) selects the DLL that runs for each connection.
- [CounterWindow.cs](CounterWindow.cs) defines the Terminal.Gui interface.

To embed an app that uses Unicode, Kitty or Sixel, keep the same `counter.connect()` call shown in [app.js](app.js). The [shared renderer](../../Terminal.Gui.Web/README.md#rendering-defaults) handles glyph spacing and graphics automatically.

To pick up C# changes, rebuild the project. To change the surrounding web page, edit the HTML or JavaScript and reload the browser.

## Test

From `Examples/WebCustomApp`, run the following commands after building the app and installing npm dependencies.

```sh
npx playwright-core install chromium
npm test
```

The test starts its own host on port 5181. Set `TEST_PORT` to change it or `BROWSER_EXECUTABLE` to select an installed Chromium-based browser. On macOS, the example's `postinstall` script restores owner execute permission on the bundled `node-pty` helper for the running Node.js architecture. The host repeats this check at startup, including after an install with scripts disabled.
