// Codex - GPT-6
using ScenarioRunner;
using UICatalog;

namespace IntegrationTests;

public class ScenarioPickerTests
{
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void Images_EscapeOrStop_ReturnsToCleanPicker (bool clickStop)
    {
        int stage = 0;
        Run (null, app =>
                   {
                       string screen = app.Driver!.ToString ();

                       switch (stage++)
                       {
                           case 0:
                               Assert.Contains ("Ready", screen);
                               ScenarioPicker picker = Assert.IsType<ScenarioPicker> (app.TopRunnableView);
                               DropDownList list = Assert.Single (picker.SubViews.OfType<DropDownList> ());
                               list.Text = "Images";
                               picker.SubViews.OfType<Button> ().Single (b => b.Enabled).InvokeCommand (Command.Accept);

                               return;

                           case 1:
                               Assert.Contains ("Running Images", screen);
                               Assert.Contains ("Esc to Stop", screen);
                               Assert.Contains ("Cell ImageView", screen);
                               Assert.Equal (2, app.TopRunnableView!.Frame.Y);
                               Assert.Equal (app.Screen.Bottom, app.TopRunnableView.Frame.Bottom);

                               if (!clickStop)
                               {
                                   app.Keyboard.RaiseKeyDownEvent (Key.Esc);

                                   return;
                               }

                               View header = Assert.IsType<ScenarioPicker> (app.SessionStack!.Last ().Runnable);
                               Button stop = header.SubViews.OfType<Button> ().Single (b => b.Enabled);
                               app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = stop.FrameToScreen ().Location, Flags = MouseFlags.LeftButtonClicked });

                               return;

                           case 2:
                               Assert.Contains ("Scenario stopped", screen);
                               Assert.Contains ("Esc to Quit", screen);
                               Assert.Equal ("Images", Assert.Single (app.TopRunnableView!.SubViews.OfType<DropDownList> ()).Text);
                               Assert.All (screen.Split ('\n').Skip (2), line => Assert.Empty (line.Trim ()));
                               Assert.Empty (app.Driver.GetOutputBuffer ().GetRasterImages ());
                               app.Keyboard.RaiseKeyDownEvent (Key.Esc);

                               return;

                           default:
                               Assert.Fail ("Unexpected application session.");

                               return;
                       }
                   });
        Assert.Equal (3, stage);
    }

    [Fact]
    public void NamedScenario_UsesFullScreen ()
    {
        Run ("images", app =>
                       {
                           Assert.Single (app.SessionStack!);
                           Assert.Equal (0, app.TopRunnableView!.Frame.Y);
                           Assert.DoesNotContain ("Esc to Stop", app.Driver!.ToString ());
                           app.Keyboard.RaiseKeyDownEvent (Key.Esc);
                       });
    }

    [Fact]
    public void NoArguments_OpensPicker ()
    {
        Run (null, app =>
                   {
                       Assert.IsType<ScenarioPicker> (app.TopRunnableView);
                       Assert.Contains ("Ready", app.Driver!.ToString ());
                       app.Keyboard.RaiseKeyDownEvent (Key.Esc);
                   }, []);
    }

    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void Benchmark_WithoutScenario_SelectsAllScenarios (bool withRun)
    {
        System.CommandLine.ParseResult parsed = Program.Parse (withRun ? ["run", "benchmark"] : ["benchmark"]);
        Assert.Empty (parsed.Errors);
        Assert.Equal ("benchmark", parsed.CommandResult.Command.Name);
        Assert.Null (parsed.GetValue<string?> ("scenario"));
        Assert.Null (parsed.GetValue<string?> ("--file"));
    }

    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void Benchmark_WithoutFile_ShowsResultsForNamedScenario (bool withRun)
    {
        int sessions = 0;
        string [] args = withRun ? ["run", "benchmark", "Buttons"] : ["benchmark", "Buttons"];
        Run (null, app =>
                   {
                       Assert.IsNotType<ScenarioPicker> (app.TopRunnableView);

                       if (++sessions == 2)
                       {
                           Assert.Equal ("Benchmark Results", app.TopRunnableView!.Title);
                           Assert.Contains ("Buttons", app.Driver!.ToString ());
                       }

                       app.Keyboard.RaiseKeyDownEvent (Key.Esc);
                   }, args);
        Assert.Equal (2, sessions);
    }

    [Fact]
    public void Benchmark_WithFile_ExportsOnlyNamedScenario ()
    {
        string path = Path.GetTempFileName ();

        try
        {
            int sessions = 0;
            Run (null, app =>
                       {
                           sessions++;
                           app.Keyboard.RaiseKeyDownEvent (Key.Esc);
                       }, ["benchmark", "Buttons", "--file", path]);
            Assert.Equal (1, sessions);
            using System.Text.Json.JsonDocument json = System.Text.Json.JsonDocument.Parse (File.ReadAllText (path));
            Assert.Equal ("Buttons", Assert.Single (json.RootElement.EnumerateArray ()).GetProperty ("Scenario").GetString ());
        }
        finally
        {
            File.Delete (path);
        }
    }

    [Theory]
    [InlineData ("Esc")]
    [InlineData ("Enter")]
    [InlineData ("OK")]
    public void UnknownScenario_ShowsDialogOverPicker (string action)
    {
        Run ("Missing", app =>
                        {
                            Assert.Contains ("Scenario 'Missing' not found.", app.Driver!.ToString ());
                            Assert.IsType<ScenarioPicker> (app.SessionStack!.Last ().Runnable);
                            Dialog dialog = Assert.IsType<Dialog> (app.TopRunnableView);

                            if (action == "OK")
                            {
                                Button ok = Assert.Single (dialog.Buttons);
                                app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = ok.FrameToScreen ().Location, Flags = MouseFlags.LeftButtonClicked });
                            }
                            else
                            {
                                app.Keyboard.RaiseKeyDownEvent (action == "Enter" ? Key.Enter : Key.Esc);
                            }

                            app.Iteration += AfterDialog;

                            void AfterDialog (object? _, EventArgs<IApplication?> e)
                            {
                                app.Iteration -= AfterDialog;
                                Assert.IsType<ScenarioPicker> (app.TopRunnableView);
                                app.LayoutAndDraw ();
                                Assert.DoesNotContain ("not found", app.Driver!.ToString ());
                                app.Keyboard.RaiseKeyDownEvent (Key.Esc);
                            }
                        });
    }

    private static void Run (string? name, Action<IApplication> inspect, string []? arguments = null)
    {
        string? previousDriver = Application.ForceDriver;
        Application.ForceDriver = DriverRegistry.Names.ANSI;
        int inspected = 0;
        Application.InstanceInitialized += OnInit;

        try
        {
            if (arguments is { })
            {
                Assert.Equal (0, Program.Main (arguments));
            }
            else
            {
                Program.RunScenario (new Runner (), name);
            }
            Assert.True (inspected > 0);
        }
        finally
        {
            Application.InstanceInitialized -= OnInit;
            Application.ForceDriver = previousDriver;
        }

        void OnInit (object? _, EventArgs<IApplication> e)
        {
            IApplication app = e.Value;
            app.AddTimeout (TimeSpan.FromSeconds (5), () => throw new TimeoutException ("Scenario runner did not exit."));
            int iterations = 0;
            app.Iteration += OnIteration;

            void OnIteration (object? _, EventArgs<IApplication?> args)
            {
                // Allow the initial session and any startup dialog to open.
                if (++iterations < 2)
                {
                    return;
                }

                app.Iteration -= OnIteration;
                app.LayoutAndDraw ();
                inspected++;
                inspect (app);
            }
        }
    }
}
