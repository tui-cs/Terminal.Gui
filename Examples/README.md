# Terminal.Gui Examples

This repository includes three ways to explore UICatalog scenarios.

| Project | Use it to |
| --- | --- |
| [UICatalog](UICatalog/README.md) | Browse and run interactive demos in your terminal. |
| [ScenarioRunner](ScenarioRunner/) | List, run, and benchmark scenarios from the command line. |
| [WebScenarioRunner](WebScenarioRunner/README.md) | Run scenarios in a browser using a local ScenarioRunner process. |

To embed your own Terminal.Gui application in a web page, see [WebCustomApp](WebCustomApp/README.md) and the [Terminal.Gui.Web embedding guide](../Terminal.Gui.Web/README.md).

## Run scenarios locally

Run the following commands from the Terminal.Gui repository root with a .NET SDK compatible with [global.json](../global.json).

To open the two-row scenario picker, run `dotnet run --project Examples/ScenarioRunner`. The explicit `run` command also opens the picker. Select a scenario and choose **Run**. Press **Esc** or click **Stop** to return to the picker. Press **Esc** again to quit. An unknown scenario name opens a dialog over the picker. A valid name runs the scenario full-screen without the picker.

To benchmark all scenarios and display the results table, run `dotnet run --project Examples/ScenarioRunner -- benchmark`. To benchmark one scenario, append its name, for example `benchmark Buttons`. The form `run benchmark Buttons` also works. To save JSON instead of opening the table, append `--file results.json`.

To open the interactive catalog, run `dotnet run --project Examples/UICatalog`.

To list scenarios and run the **Images** demo directly, run these commands.

```sh
dotnet run --project Examples/ScenarioRunner -- list
dotnet run --project Examples/ScenarioRunner -- run Images
```

To use the browser, install Node.js 22 or later with npm and follow the [WebScenarioRunner setup instructions](WebScenarioRunner/README.md#set-up-webscenariorunner). The guide also covers [browser tests](WebScenarioRunner/README.md#run-the-browser-tests) for Unicode, Kitty, and Sixel.

## Build standalone examples against local source

The standalone example apps live in [tui-cs/Examples](https://github.com/tui-cs/Examples). To build them against your local Terminal.Gui source, clone that repository alongside this one and run these commands from the Terminal.Gui repository root.

```sh
cd ../Examples
dotnet build -p:TerminalGuiRoot=../Terminal.Gui
```
