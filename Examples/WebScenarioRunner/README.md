# Web Scenario Runner

The local web host lists UICatalog scenarios through ScenarioRunner. Each run starts a separate ScenarioRunner process in a pseudoterminal. xterm.js displays its output and forwards input and window size changes over a WebSocket.

## Run locally

Install Node.js 22 or later and the .NET SDK selected by the repository's `global.json`. From the repository root, run:

```powershell
dotnet build Examples/ScenarioRunner/ScenarioRunner.csproj
cd Examples/WebScenarioRunner
npm ci
npm start
```

Open [the scenario picker](http://127.0.0.1:5178). Select **Buttons**, click **Run**, and type in the text field. Click **Text Changer** to append an exclamation mark. Click **Stop** to return to the picker.

To check Unicode rendering, run **Markdown Tables** and inspect the row with `界`, an accented letter, and `👩‍💻`. The table borders should align across that row and the surrounding rows.

In **Character Map**, use the right-hand table to navigate through Arabic and the ranges around Box Drawing. The prototype uses prerelease xterm.js packages for newer Unicode width tables and WebGL to position glyphs on the cell grid. Browsers without WebGL use the DOM renderer, where some fallback fonts can still cause visual drift.

Character Map uses the browser’s system fonts. When a supported Linear B font is installed, the browser measures its glyphs and scales wide signs to fit their cells. It draws a dashed box for U+FFFC while retaining the original code point for selection and copying.

The host forwards browser resize events to the PTY. On Windows, shrinking the browser can leave stale cells at the right edge. To redraw from a clean screen, stop and rerun the scenario at the new size.

Set `PORT` to change the loopback port. Set `SCENARIO_RUNNER_DLL` to an absolute DLL path to use a different build. The host binds to IPv4 loopback and accepts WebSocket requests from the picker origin.

To shut down the web host, press Ctrl+C in the terminal running it. If the host remains open, run `npm stop` from a second terminal in this directory. Use the same `PORT` in both terminals if you changed it. Wait for the host to stop before running `npm ci`, since Windows locks the ConPTY module while Node has it loaded.

If npm blocks the `node-pty` install scripts on a platform that needs to build the native module, approve that package's scripts using `npm install-scripts approve node-pty` and follow the [node-pty build prerequisites](https://github.com/microsoft/node-pty#dependencies).

## Run the Unicode regression tests

After building ScenarioRunner and running `npm ci`, run `npm test` from this directory. On Windows, the tests use Microsoft Edge if Playwright's Chromium is missing. To install Playwright's Chromium, run:

```powershell
npx playwright-core install chromium
```

To use an existing Chromium-based browser, set `BROWSER_EXECUTABLE` to its executable path before running `npm test`. The test starts its own loopback server on port 5179. Set `TEST_PORT` to use another port.
