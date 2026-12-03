using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;

namespace UICatalog.Scenarios;

[ScenarioMetadata ("Threading", "Demonstration of how to use threading in different ways")]
[ScenarioCategory ("Threading")]
public class Threading : Scenario
{
    private IApplication _app;
    private readonly ObservableCollection<string> _log = [];
    private Action _action;
    private Button _btnActionCancel;
    private CancellationTokenSource _cancellationTokenSource;
    private EventHandler _handler;
    private ListView _itemsList;
    private Action _lambda;
    private ListView _logJob;
    private Action _sync;

    private LogarithmicTimeout _logarithmicTimeout;
    private NumericUpDown _numberLog;
    private Button _btnLogarithmic;
    private object _timeoutObj;

    private SmoothAcceleratingTimeout _smoothTimeout;
    private NumericUpDown _numberSmooth;
    private Button _btnSmooth;
    private object _timeoutObjSmooth;

    public override void Main ()
    {
        using IApplication app = Application.Create ();
        app.Init ();
        _app = app;

        using Window win = new ();
        win.Title = GetQuitKeyAndName ();
        _action = LoadData;

        _lambda = async () =>
                  {
                      _itemsList.Source = null;
                      LogJob ("Loading task lambda");
                      ObservableCollection<string> items = await LoadDataAsync ();
                      LogJob ("Returning from task lambda");
                      await _itemsList.SetSourceAsync (items);
                  };

        _handler = async (_, _) =>
                   {
                       _itemsList.Source = null;
                       LogJob ("Loading task handler");
                       ObservableCollection<string> items = await LoadDataAsync ();
                       LogJob ("Returning from task handler");
                       await _itemsList.SetSourceAsync (items);
                   };

        _sync = () =>
                {
                    _itemsList.Source = null;
                    LogJob ("Loading task synchronous");

                    ObservableCollection<string> items =
                        ["One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten"];
                    LogJob ("Returning from task synchronous");
                    _itemsList.SetSource (items);
                };

        _btnActionCancel = new Button { X = 1, Y = 1, Text = "Cancelable Load Items" };
        _btnActionCancel.Accepting += (_, _) => _app?.Invoke (CallLoadItemsAsync);

        win.Add (new Label { X = Pos.X (_btnActionCancel), Y = Pos.Y (_btnActionCancel) + 4, Text = "Data Items:" });

        _itemsList = new ListView
        {
            X = Pos.X (_btnActionCancel),
            Y = Pos.Y (_btnActionCancel) + 6,
            Width = 10,
            Height = 10,
            SchemeName = SchemeManager.SchemesToSchemeName (Schemes.Accent)
        };

        win.Add (new Label { X = Pos.Right (_itemsList) + 10, Y = Pos.Y (_btnActionCancel) + 4, Text = "Task Logs:" });

        _logJob = new ListView
        {
            X = Pos.Right (_itemsList) + 10,
            Y = Pos.Y (_itemsList),
            Width = 50,
            Height = Dim.Fill (),
            SchemeName = SchemeManager.SchemesToSchemeName (Schemes.Accent),
            Source = new ListWrapper<string> (_log)
        };

        TextField text = new () { X = 1, Y = 3, Width = 100, Text = "Type anything after press the button" };

        _btnLogarithmic = new Button ()
        {
            X = 50,
            Y = 4,
            Text = "Start Log Counter"
        };
        _btnLogarithmic.Accepting += StartStopLogTimeout;

        _numberLog = new NumericUpDown ()
        {
            X = Pos.Right (_btnLogarithmic),
            Y = 4,
        };

        _btnSmooth = new Button ()
        {
            X = Pos.Right (_numberLog),
            Y = 4,
            Text = "Start Smooth Counter"
        };
        _btnSmooth.Accepting += StartStopSmoothTimeout;

        _numberSmooth = new NumericUpDown ()
        {
            X = Pos.Right (_btnSmooth),
            Y = 4,
        };


        Button btnAction = new () { X = 80, Y = 10, Text = "Load Data Action" };
        btnAction.Accepted += (_, _) => _action.Invoke ();
        Button btnLambda = new () { X = 80, Y = 12, Text = "Load Data Lambda" };
        btnLambda.Accepted += (_, _) => _lambda.Invoke ();
        Button btnHandler = new () { X = 80, Y = 14, Text = "Load Data Handler" };
        btnHandler.Accepted += (_, _) => _handler.Invoke (null, EventArgs.Empty);
        Button btnSync = new () { X = 80, Y = 16, Text = "Load Data Synchronous" };
        btnSync.Accepted += (_, _) => _sync.Invoke ();
        Button btnMethod = new () { X = 80, Y = 18, Text = "Load Data Method" };
        btnMethod.Accepted += async (_, _) => await MethodAsync ();
        Button btnClearData = new () { X = 80, Y = 20, Text = "Clear Data" };

        btnClearData.Accepted += (_, _) =>
                                {
                                    _itemsList.Source = null;
                                    LogJob ("Cleaning Data");
                                };
        Button btnQuit = new () { X = 80, Y = 22, Text = "Quit" };
        btnQuit.Accepted += (_, _) => win.RequestStop ();

        win.Add (
                 _itemsList,
                 _btnActionCancel,
                 _logJob,
                 text,
                 _btnLogarithmic,
                 _numberLog,
                 _btnSmooth,
                 _numberSmooth,
                 btnAction,
                 btnLambda,
                 btnHandler,
                 btnSync,
                 btnMethod,
                 btnClearData,
                 btnQuit
                );

        void WinLoaded (object sender, EventArgs args)
        {
            _btnActionCancel.SetFocus ();
            win.IsModalChanged -= WinLoaded;
        }

        win.IsModalChanged += WinLoaded;

        app.Run (win);

        // Esc / Quit end the session without pressing Cancel — stop any in-flight load.
        _cancellationTokenSource?.Cancel ();
    }

    private bool LogTimeout ()
    {
        _numberLog.Value++;
        _logarithmicTimeout.AdvanceStage ();
        return true;
    }
    private bool SmoothTimeout ()
    {
        _numberSmooth.Value++;
        _smoothTimeout.AdvanceStage ();
        return true;
    }

    private void StartStopLogTimeout (object sender, CommandEventArgs e)
    {
        if (_timeoutObj != null)
        {
            _btnLogarithmic.Text = "Start Log Counter";
            _app?.TimedEvents?.Remove (_timeoutObj);
            _timeoutObj = null;
        }
        else
        {
            _btnLogarithmic.Text = "Stop Log Counter";
            _logarithmicTimeout = new LogarithmicTimeout (TimeSpan.FromMilliseconds (500), LogTimeout);
            _timeoutObj = (_app?.TimedEvents!).Add (_logarithmicTimeout);
        }
    }

    private void StartStopSmoothTimeout (object sender, CommandEventArgs e)
    {
        if (_timeoutObjSmooth != null)
        {
            _btnSmooth.Text = "Start Smooth Counter";
            _app?.TimedEvents?.Remove (_timeoutObjSmooth);
            _timeoutObjSmooth = null;
        }
        else
        {
            _btnSmooth.Text = "Stop Smooth Counter";
            _smoothTimeout = new SmoothAcceleratingTimeout (TimeSpan.FromMilliseconds (500), TimeSpan.FromMilliseconds (50), 0.5, SmoothTimeout);
            _timeoutObjSmooth = _app?.TimedEvents?.Add (_smoothTimeout);
        }
    }

    private async void CallLoadItemsAsync ()
    {
        // Cancel click: cancel the running load; do not replace the source.
        if (_btnActionCancel.Text == "Cancel")
        {
            _btnActionCancel.Text = "Cancelable Load Items";
            await _cancellationTokenSource?.CancelAsync ()!;

            return;
        }

        // Capture before any await — fields may be reassigned or disposed after Run returns.
        IApplication app = _app;
        Button button = _btnActionCancel;
        ListView itemsList = _itemsList;
        ListView logJob = _logJob;
        ObservableCollection<string> log = _log;

        SessionToken owner = app.SessionStack?.FirstOrDefault (
            token => ReferenceEquals (token.Runnable, app.TopRunnable));

        if (owner is null)
        {
            return;
        }

        _cancellationTokenSource?.Dispose ();
        CancellationTokenSource load = new ();
        _cancellationTokenSource = load;
        CancellationToken cancellationToken = load.Token;

        itemsList.Source = null;
        button.Text = "Cancel";
        LogJobOn (log, logJob, "Clicked the button");
        LogJobOn (log, logJob, $"Calling task Thread:{Thread.CurrentThread.ManagedThreadId} {DateTime.Now}");

        try
        {
            ObservableCollection<string> items = await Task.Run (
                () => LoadItemsAsync (cancellationToken),
                cancellationToken).ConfigureAwait (false);

            // Marshal UI updates onto the session's UI thread (same idea as MethodAsync).
            await app.InvokeAsync (
                owner,
                () =>
                {
                    LogJobOn (log, logJob, $"Returned from task Thread:{Thread.CurrentThread.ManagedThreadId} {DateTime.Now}");
                    itemsList.SetSource (items);
                    itemsList.SetNeedsDraw ();
                    LogJobOn (log, logJob, $"Finished populate list view Thread:{Thread.CurrentThread.ManagedThreadId} {DateTime.Now}");
                    button.Text = "Cancelable Load Items";
                },
                cancellationToken).ConfigureAwait (false);
        }
        catch (OperationCanceledException)
        {
            // Cancel button, Esc/Quit, or session ended before the result reached the UI.
            string cancellationLog = $"Cancellation observed Thread:{Thread.CurrentThread.ManagedThreadId} {DateTime.Now}";
            try
            {
                await app.InvokeAsync (
                    owner,
                    () =>
                    {
                        LogJobOn (log, logJob, "Task was canceled!");
                        LogJobOn (log, logJob, cancellationLog);

                        if (ReferenceEquals (_cancellationTokenSource, load))
                        {
                            button.Text = "Cancelable Load Items";
                        }
                    });
            }
            catch (OperationCanceledException)
            {
                // Session already gone.
            }
            catch (NotInitializedException)
            {
                // App disposed.
            }
        }
        catch (NotInitializedException)
        {
            // App disposed while the background request was still running.
        }
    }

    private async void LoadData ()
    {
        _itemsList.Source = null;
        LogJob ("Loading task");
        ObservableCollection<string> items = await LoadDataAsync ();
        LogJob ("Returning from task");
        await _itemsList.SetSourceAsync (items);
    }

    private async Task<ObservableCollection<string>> LoadDataAsync ()
    {
        _itemsList.Source = null;
        LogJob ("Starting delay");
        await Task.Delay (3000);
        LogJob ("Finished delay");

        return
        [
            "One",
            "Two",
            "Three",
            "Four",
            "Five",
            "Six",
            "Seven",
            "Eight",
            "Nine",
            "Ten",
            "Eleven",
            "Twelve",
            "Thirteen",
            "Fourteen",
            "Fifteen",
            "Sixteen",
            "Seventeen",
            "Eighteen",
            "Nineteen",
            "Twenty"
        ];
    }

    private async Task<ObservableCollection<string>> LoadItemsAsync (CancellationToken cancellationToken)
    {
        // Honor cancel so Esc / Cancel stops the delay instead of finishing after shutdown.
        await Task.Delay (5000, cancellationToken).ConfigureAwait (false);

        return ["One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten"];
    }

    // Safe when called only on the UI thread (or with already-captured collections).
    private void LogJobOn (ObservableCollection<string> log, ListView logJob, string job)
    {
        log.Add (job);
        logJob.MoveDown ();
    }

    // Keep existing LogJob for the other demo buttons (still UI-thread only):
    private void LogJob (string job)
    {
        _log.Add (job);
        _logJob.MoveDown ();
    }

    private async Task MethodAsync ()
    {
        _itemsList.Source = null;
        LogJob ("Loading task method");
        ObservableCollection<string> items = ["One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten"];
        SessionToken owner = _app.SessionStack?.FirstOrDefault (token => ReferenceEquals (token.Runnable, _app.TopRunnable));

        if (owner is null)
        {
            return;
        }

        try
        {
            await Task.Run (async () =>
            {
                await Task.Delay (3000).ConfigureAwait (false);
                await _app.InvokeAsync (owner, () =>
                {
                    LogJob ("Returning from task method");
                    _itemsList.SetSource (items);
                    _itemsList.SetNeedsDraw ();
                }).ConfigureAwait (false);
            });
        }
        catch (OperationCanceledException)
        {
            // The runnable ended before the background result reached the UI.
        }
        catch (NotInitializedException)
        {
            // The application was disposed while the background request was still running.
        }
    }
}
