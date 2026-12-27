# Terminal.Gui Examples

This repository now keeps only:

- `UICatalog` - the main demo app
- `ScenarioRunner` - scenario automation tool

All other examples were moved to the [tui-cs/Examples](https://github.com/tui-cs/Examples) repository.

## Run scenarios

To open the two-row scenario picker, run `dotnet run --project Examples/ScenarioRunner`. The explicit `run` command also opens the picker. Select a scenario and choose **Run**. Press **Esc** or click **Stop** to return to the picker. Press **Esc** again to quit. An unknown scenario name opens a dialog over the picker. A valid name runs the scenario full-screen without the picker.

To benchmark all scenarios and display the results table, run `dotnet run --project Examples/ScenarioRunner -- benchmark`. To benchmark one scenario, append its name, for example `benchmark Buttons`. The form `run benchmark Buttons` also works. To save JSON instead of opening the table, append `--file results.json`.

## Building Examples Against Local Source

The [tui-cs/Examples](https://github.com/tui-cs/Examples) repo supports building against your local Terminal.Gui source (instead of the NuGet package) to catch breaking changes immediately:

```bash
cd ../Examples
dotnet build -p:TerminalGuiRoot=../Terminal.Gui
```
