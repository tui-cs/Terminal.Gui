#nullable enable
using System.Collections.ObjectModel;
using Terminal.Gui.App;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using UICatalog;

namespace ScenarioRunner;

internal sealed class ScenarioPicker : Runnable
{
    private const int HeaderRows = 2;
    private readonly Button _stop;
    private readonly DropDownList _scenarios;
    private bool _runRequested;

    internal ScenarioPicker (ObservableCollection<string> names, string selected, bool running, string status)
    {
        Height = HeaderRows;
        Label label = new () { Text = "Scenario: " };
        _scenarios = new DropDownList
        {
            X = Pos.Right (label),
            Width = Dim.Func (_ => Math.Clamp (Viewport.Width - 32, 1, 36)),
            Source = new ListWrapper<string> (names),
            Text = selected,
            Enabled = !running
        };
        Button run = new () { X = Pos.Right (_scenarios) + 1, Text = "_Run", Enabled = !running, ShadowStyle = null };
        _stop = new Button { X = Pos.Right (run) + 1, Text = "_Stop", Enabled = running, ShadowStyle = null };
        Label hint = new () { X = Pos.AnchorEnd (), Y = 1, Text = running ? "Esc to Stop" : "Esc to Quit" };
        Label message = new () { Y = 1, Width = Dim.Fill (12), Text = status };
        Add (label, _scenarios, run, _stop, message, hint);

        run.Accepting += (_, e) =>
                         {
                             e.Handled = true;
                             _runRequested = true;
                             App!.RequestStop (this);
                         };
        _stop.Accepting += (_, e) =>
                           {
                               e.Handled = true;
                               App!.RequestStop ();
                           };
    }

    internal static void Run (Runner runner, string? missingName)
    {
        ObservableCollection<string> names = new (Scenario.GetScenarios ().Select (s => s.GetName ()));
        string selected = names [0];
        string status = "Ready";

        while (true)
        {
            // Each scenario owns its application and driver. Release the picker's
            // terminal before entering Main, then recreate it after Main returns.
            using (IApplication app = Application.Create ())
            {
                app.Init ();
                using ScenarioPicker picker = new (names, selected, false, status);

                if (missingName is { } name)
                {
                    app.AddTimeout (TimeSpan.Zero, () =>
                                                  {
                                                      MessageBox.Query (app, "Scenario Runner", $"Scenario '{name}' not found.", "OK");

                                                      return false;
                                                  });
                    missingName = null;
                }

                app.Run (picker);

                if (!picker._runRequested)
                {
                    return;
                }

                selected = picker._scenarios.Text;
            }

            RunWithHeader (runner, names, selected);
            status = "Scenario stopped";
        }
    }

    private static void RunWithHeader (Runner runner, ObservableCollection<string> names, string selected)
    {
        // These application lifecycle events are thread-local. Named CLI runs
        // and benchmarks never install the picker.
        Dictionary<IApplication, (ScenarioPicker Header, SessionToken Token)> headers = [];
        Application.InstanceInitialized += Attach;
        Application.InstanceDisposed += Detach;

        try
        {
            runner.RunScenario (selected, false);
        }
        finally
        {
            Application.InstanceInitialized -= Attach;
            Application.InstanceDisposed -= Detach;
        }

        void Attach (object? _, EventArgs<IApplication> e)
        {
            ScenarioPicker header = new (names, selected, true, $"Running {selected}");
            SessionToken token = e.Value.Begin (header)!;
            headers.Add (e.Value, (header, token));
            e.Value.SessionBegun += header.OnSessionBegun;
            e.Value.Mouse.MouseEvent += header.OnApplicationMouse;
        }

        void Detach (object? _, EventArgs<IApplication> e)
        {
            if (!headers.Remove (e.Value, out (ScenarioPicker Header, SessionToken Token) session))
            {
                return;
            }

            e.Value.SessionBegun -= session.Header.OnSessionBegun;
            e.Value.Mouse.MouseEvent -= session.Header.OnApplicationMouse;
            e.Value.End (session.Token);
            session.Header.Dispose ();
        }
    }

    private void OnSessionBegun (object? _, SessionTokenEventArgs e)
    {
        // Only move the scenario root. Nested dialogs retain their own layout.
        if (App?.SessionStack?.Count == 2 && e.State.Runnable is View root)
        {
            root.Y = HeaderRows;
        }
    }

    private void OnApplicationMouse (object? _, Mouse mouse)
    {
        // Only the top session gets normal mouse dispatch. Route the header's
        // Stop click explicitly while the scenario owns focus.
        if (!mouse.Flags.HasFlag (MouseFlags.LeftButtonClicked) || !_stop.FrameToScreen ().Contains (mouse.ScreenPosition))
        {
            return;
        }

        mouse.Handled = true;
        _stop.InvokeCommand (Command.Accept);
    }
}
