# Web Scenario Runner

The local web host lists UICatalog scenarios through ScenarioRunner. Each run starts a separate ScenarioRunner process in a pseudoterminal. xterm.js displays its output and forwards input and window size changes over a WebSocket.

The picker uses the shared [Terminal.Gui.Web](../../Terminal.Gui.Web/README.md) component. To embed a single application in a custom page, see [WebCustomApp](../WebCustomApp/README.md).

## Set up WebScenarioRunner

On Windows, Linux, or macOS, install Node.js 22 or later with npm and a .NET 10 SDK compatible with the repository's [global.json](../../global.json). To check the tools, build ScenarioRunner, and install the web dependencies, run these commands from the repository root.

```sh
node --version
npm --version
dotnet --version
dotnet build Examples/ScenarioRunner/ScenarioRunner.csproj
cd Examples/WebScenarioRunner
npm ci
```

On macOS, the example's `postinstall` script restores owner execute permission on the bundled `node-pty` helper for the running Node.js architecture. The host repeats this check at startup, including after an install with scripts disabled.

To pick up C# changes, run `dotnet build ../ScenarioRunner` from this directory. The host uses `../ScenarioRunner/bin/Debug/net10.0/ScenarioRunner.dll` by default.

## Run locally

To start the interactive host, run this command from `Examples/WebScenarioRunner`.

```sh
npm start
```

This example installs a local copy of [@terminal-gui/web](../../Terminal.Gui.Web/README.md). To pick up changes in `Terminal.Gui.Web`, stop the host, run `npm ci` again in this directory and restart it.

Open [the scenario picker](http://127.0.0.1:5178). The first item is selected by default. Choose any scenario and click **Run**. To return to the picker, press **Esc** in the terminal or click **Stop**. If a dialog is open, **Esc** may close it first.

To quit the picker, close the browser tab with **Ctrl+W** on Windows or Linux, or **⌘W** on macOS. The local server keeps running.

To check Unicode rendering, run **Markdown Tables** and inspect the row with `界`, an accented letter, and `👩‍💻`. The table borders should align across that row and the surrounding rows.

In **Character Map**, use the right-hand table to navigate through Arabic and the ranges around Box Drawing. The prototype uses prerelease xterm.js packages for newer Unicode width tables and WebGL to position glyphs on the cell grid. Browsers without WebGL use the DOM renderer, where some fallback fonts can still cause visual drift.

All scenarios use the same Terminal.Gui.Web renderer and the browser’s system fonts. When a supported Linear B font is installed, the browser measures its glyphs and scales wide signs to fit their cells. It draws a dashed box for U+FFFC while retaining the original code point for selection and copying.

The host forwards browser resize events to the PTY. On Windows, shrinking the browser can leave stale cells at the right edge. To redraw from a clean screen, stop and rerun the scenario at the new size.

Set `PORT` to change the loopback port. Set `SCENARIO_RUNNER_DLL` to an absolute DLL path to use a different build. The host binds to IPv4 loopback and accepts WebSocket requests from the picker origin.

Windows and WSL can share localhost. If one host already occupies port 5178, start the other on a different port. From PowerShell in `Examples/WebScenarioRunner`, run the following and open [the Windows picker](http://127.0.0.1:5182).

```powershell
$env:PORT = '5182'
npm.cmd start
```

To shut down the web host, press Ctrl+C in the terminal running it. If the host remains open, run `npm stop` from a second terminal in this directory. Use the same `PORT` in both terminals if you changed it. Wait for the host to stop before running `npm ci`, since Windows locks the ConPTY module while Node has it loaded.

If npm blocks the `node-pty` install scripts on a platform that needs to build the native module, approve that package's scripts using `npm install-scripts approve node-pty` and follow the [node-pty build prerequisites](https://github.com/microsoft/node-pty#dependencies).

## Run the browser tests

To run the Unicode, Kitty, and Sixel tests after setup, install Playwright's headless Chromium and run the suite from `Examples/WebScenarioRunner`. The tests start and stop their own hosts, so you can skip `npm start`.

```sh
npx playwright-core install chromium --only-shell
npm test
```

For subsequent runs, use `npm test` alone. Repeat the browser installation after upgrading Playwright. On Windows, the tests use Microsoft Edge if the full Playwright Chromium executable is missing. To use Playwright Chromium on Windows, omit `--only-shell` from the install command. To use an existing Chromium-based browser, set `BROWSER_EXECUTABLE` to its executable path before running `npm test`.

The Unicode tests use loopback port 5179. Set `TEST_PORT` to use another port.

## Run and test raster graphics

Run **Images** and select **Raster graphics**. The host enables Kitty and Sixel rendering on native Windows with node-pty’s bundled ConPTY, and on Linux and macOS with a Unix PTY. Use the **Raster protocol** selector to switch between them. The browser applies a compatibility fix for the pinned xterm.js add-on so Terminal.Gui can clear Kitty placements and reuse uploaded images.

To compare Kitty rendering paths, select **Kitty** under **Raster protocol**. Leave **Exact Kitty sizing** checked and click **Start Fire**. Repeat with the checkbox cleared. The color bars should stay visible during both runs. With exact sizing enabled, a fitted image that spans partial cells uses native pixel dimensions. To exercise that path manually, resize the terminal if the image fits whole cells.

The tests check the capability matrix, Kitty or Sixel commands on the WebSocket, and visible color bars in browser screenshots. Both Kitty tests track a red pixel on every animation frame to catch brief gaps. A separate Mandelbrot test checks that the Kitty progress bar renders on the fire progress row.

The Kitty and Sixel regressions run as part of `npm test` on all three platforms. To run just the raster tests after building ScenarioRunner and setting up Chromium or Edge, use `node --test test/raster.test.mjs`. The test host listens on port 5180 by default. Set `RASTER_TEST_PORT` to change it.

### WSL

Use an Ubuntu WSL checkout with Linux builds of Node.js, npm, and the .NET SDK on its PATH. Keep its `node_modules` separate from any Windows install so both hosts load the correct native PTY module.

From the repository root in WSL:

```bash
dotnet build Examples/ScenarioRunner/ScenarioRunner.csproj
cd Examples/WebScenarioRunner
npm ci
npm start
```

If Linux npm blocks the native PTY build, run `npm install-scripts approve node-pty` and `npm rebuild node-pty` in the WSL checkout. The build needs Python, make, and a C++ compiler. Check `command -v node npm` if WSL picks up a Windows npm executable.

Open [the scenario picker](http://127.0.0.1:5178) in a browser on Windows, Linux, or macOS when the host runs locally. For a host running in WSL, use a browser on Windows or in Ubuntu through WSLg. Choose any scenario and click **Run**. Click **Stop** to end the session.

To run the tests directly inside Ubuntu WSL, install Playwright’s Linux Chromium after `npm ci`. Run these commands from the WSL checkout’s `Examples/WebScenarioRunner` directory:

```bash
node node_modules/playwright-core/cli.js install chromium
npm test
```

The browser is installed in your WSL user cache. Windows tests use their own browser installation or the installed Edge fallback.

To run the raster regressions from Windows against the running WSL host, use this command in the Windows checkout’s `Examples/WebScenarioRunner` directory:

```powershell
$env:RASTER_TEST_URL = 'http://127.0.0.1:5178'
node --test test/raster.test.mjs
```

### Check whether the host is running

From PowerShell, query the scenario endpoint:

```powershell
(Invoke-WebRequest http://127.0.0.1:5180/scenarios -TimeoutSec 2).StatusCode
```

Status `200` means the host is responding. A connection error or timeout means it did not respond. Use port 5180 for the raster test host, 5178 for a regular `npm start`, or the port you configured. If you set `RASTER_TEST_URL`, use that host’s URL.

Each raster test stops its own host on success or ordinary failure. Forcibly terminating the test runner can prevent cleanup. When you set `RASTER_TEST_URL`, the tests leave the existing host running. To stop it, set `PORT` to the host’s port and run `npm stop` from this directory. In WSL, you can also run `PORT=5178 node stop.mjs`, substituting the host’s port.
