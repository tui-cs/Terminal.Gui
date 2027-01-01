using System.Diagnostics;
using System.Runtime.ExceptionServices;
using Terminal.Gui.Configuration;
using Wcwidth;
using Trace = Terminal.Gui.Tracing.Trace;

namespace Terminal.Gui.App;

internal partial class ApplicationImpl
{
    /// <inheritdoc/>
    public int? MainThreadId { get; set; }

    /// <inheritdoc/>
    public bool Initialized { get; set; }

    internal SynchronizationContext? SynchronizationContext { get; private set; }

    /// <inheritdoc/>
    public event EventHandler<EventArgs<bool>>? InitializedChanged;

    /// <inheritdoc/>
    public IApplication Init (string? driverName = null)
    {
        if (Initialized)
        {
            Logging.Error ("Init called multiple times without shutdown, aborting.");

            throw new InvalidOperationException ("Init called multiple times without Shutdown");
        }

        MainThreadId = Thread.CurrentThread.ManagedThreadId;

        Trace.Lifecycle (MainThreadId?.ToString (), "Init", $"driverName: {driverName}");

        // In Application.Init(), before starting the input thread:
        // Pre-warm the Wcwidth static cache to prevent ZeroTable._lookup race condition
        // See: https://github.com/spectreconsole/wcwidth/issues/11
        _ = UnicodeCalculator.GetWidth (new Rune ('A'));

        // Thread-safe fence check: Ensure we're not mixing application models
        // Use lock to make check-and-set atomic
        lock (_modelUsageLock)
        {
            // If this is a legacy static instance and instance-based model was used, throw
            if (this == _instance && ModelUsage == ApplicationModelUsage.InstanceBased)
            {
                throw new InvalidOperationException (ERROR_LEGACY_AFTER_MODERN);
            }

            // If this is an instance-based instance and legacy static model was used, throw
            if (this != _instance && ModelUsage == ApplicationModelUsage.LegacyStatic)
            {
                throw new InvalidOperationException (ERROR_MODERN_AFTER_LEGACY);
            }

            // If no model has been set yet, set it now based on which instance this is
            if (ModelUsage == ApplicationModelUsage.None)
            {
                ModelUsage = this == _instance ? ApplicationModelUsage.LegacyStatic : ApplicationModelUsage.InstanceBased;
            }
        }

        if (!string.IsNullOrWhiteSpace (driverName))
        {
            _driverName = driverName;
        }

        if (string.IsNullOrWhiteSpace (_driverName))
        {
            _driverName = ForceDriver;
        }

        // Reset keyboard to ensure fresh state with default bindings
        _keyboard = new ApplicationKeyboard { App = this };

        CreateDriver (_driverName);

        lock (_dispatchLock)
        {
            _inlineOutputGeneration++;
            _inlineOutputUnits = 0;
            _inlineOutputOutstanding = 0;
            _inlineOutputFailure = null;
            _inlineScreenSized = false;
            _inlineResize = null;
            _inlineScreenHasValidOwnership = false;
            _inlineOriginEstablished = false;
            _screen = null;
            Volatile.Write (ref _dispatchStopping, false);

            // Created here; installed as the thread's ambient context only while Run is executing
            // (see Run). Begin and End leave the caller's context alone: a Begin-only session has no loop
            // to drain continuations, so installing it there strands them (#5680). Installing at Init time
            // would also strand an await between Init and Run (#5636).
            SynchronizationContext = new MainLoopSyncContext (this);
            Initialized = true;
        }

        RaiseInitializedChanged (this, new EventArgs<bool> (true));
        SubscribeDriverEvents ();

        _result = null;

        // Raise static event for modern instance-based model
        Application.RaiseInstanceInitialized (this);

        return this;
    }

    #region IDisposable Implementation

    private readonly Lock _disposeLock = new ();
    private bool _disposed;
    private int _disposingThreadId;
    private TaskCompletionSource? _disposeCompletion;

    /// <summary>
    ///     Disposes the application instance and releases all resources.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This method implements the <see cref="IDisposable"/> pattern and performs the same cleanup
    ///         as <see cref="IDisposable.Dispose"/>, but without returning a result.
    ///     </para>
    ///     <para>
    ///         After calling <see cref="Dispose()"/>, use <see cref="GetResult"/> or <see cref="IApplication.GetResult{T}"/>
    ///         to retrieve the result from the last run session.
    ///     </para>
    /// </remarks>
    public void Dispose ()
    {
        Dispose (true);
        GC.SuppressFinalize (this);
    }

    /// <summary>
    ///     Disposes the application instance and releases all resources.
    /// </summary>
    /// <param name="disposing">
    ///     <see langword="true"/> if called from <see cref="Dispose()"/>;
    ///     <see langword="false"/> if called from finalizer.
    /// </param>
    protected virtual void Dispose (bool disposing)
    {
        if (!disposing)
        {
            return;
        }

        int threadId = Environment.CurrentManagedThreadId;
        TaskCompletionSource? pending;

        lock (_disposeLock)
        {
            if (_disposed || _disposingThreadId == threadId)
            {
                return;
            }

            pending = _disposeCompletion;

            if (pending is null)
            {
                _disposeCompletion = new (TaskCreationOptions.RunContinuationsAsynchronously);
                _disposingThreadId = threadId;
            }
        }

        if (pending is not null)
        {
            // Stop needs the render gate. Begin raises SessionBegun under the session lock,
            // and dispatch checks can read custom IRunnable state under the dispatch lock.
            // Waiting while holding any of these locks can block the disposing thread.
            if (Coordinator is IInlineRenderCoordinator { IsRenderGateHeldByCurrentThread: true }
                || _sessionStackLock.IsHeldByCurrentThread || _dispatchLock.IsHeldByCurrentThread)
            {
                Logging.Debug ("Concurrent Dispose returned because the caller holds a lock needed by teardown.");

                return;
            }

            pending.Task.GetAwaiter ().GetResult ();

            return;
        }

        try
        {
            DisposeCore ();
        }
        finally
        {
            lock (_disposeLock)
            {
                // Allow re-initialization of the legacy singleton for the sequence
                // Application.Init () -> Application.Shutdown () -> Application.Init ().
                // Modern instances stay disposed even if a notification failed because
                // DisposeCore completed teardown before rethrowing that failure.
                _disposed = this != _instance;
                _disposingThreadId = 0;
                _disposeCompletion!.SetResult ();
                _disposeCompletion = null;
            }
        }
    }

    /// <summary>
    ///     Core disposal logic - same as Shutdown() but without returning result.
    /// </summary>
    private void DisposeCore ()
    {
        ExceptionDispatchInfo? failure = null;
        bool wasInitialized = Initialized;

        // Publish shutdown before waiting for the render gate so nested modal loops can unwind.
        RunCollectingFailure (StopDispatching, ref failure);
        RunCollectingFailure (() => Coordinator?.Stop (), ref failure);

        // Raise InstanceDisposed before the DEBUG assertions so tests can unsubscribe from instance events.
        RunCollectingFailure (() => Application.RaiseInstanceDisposed (this), ref failure);

#if DEBUG
        if (wasInitialized)
        {
            RunCollectingFailure (() => AssertNoEventSubscribers (nameof (Iteration), Iteration), ref failure);
            RunCollectingFailure (() => AssertNoEventSubscribers (nameof (SessionBegun), SessionBegun), ref failure);
            RunCollectingFailure (() => AssertNoEventSubscribers (nameof (SessionEnded), SessionEnded), ref failure);
            RunCollectingFailure (() => AssertNoEventSubscribers (nameof (ScreenChanged), ScreenChanged), ref failure);
        }
#endif

        RunCollectingFailure (() => ResetState (), ref failure);
        RunCollectingFailure (TuiJsonErrors.Print, ref failure);

        if (wasInitialized)
        {
            bool init = Initialized;
            RunCollectingFailure (() => RaiseInitializedChanged (this, new EventArgs<bool> (in init)), ref failure);
        }

        // Clear InitializedChanged after the shutdown notification to release subscribers.
        InitializedChanged = null;
        failure?.Throw ();
    }

    #endregion IDisposable Implementation

    /// <summary>Shutdown an application initialized with <see cref="Init"/>.</summary>
    [Obsolete ("Use Dispose() or a using statement instead. This method will be removed in a future version.")]
    public object? Shutdown ()
    {
        // Shutdown is now just a wrapper around Dispose that returns the result
        object? result = GetResult ();
        Dispose ();

        return result;
    }

    private object? _result;

    /// <inheritdoc/>
    public object? GetResult () => _result;

    /// <inheritdoc/>
    public void ResetState (bool ignoreDisposed = false)
    {
        Trace.Lifecycle (MainThreadId?.ToString (), "Shutdown");
        ExceptionDispatchInfo? failure = null;

        // === 0. Stop dispatching and stop all timers ===
        RunCollectingFailure (StopDispatching, ref failure);
        RunCollectingFailure (TimedEvents.StopAll, ref failure);

        // === 1. Stop all running runnables ===
        // Pair with Begin's shutdown check so every published session is included.
        SessionToken [] sessions;

        lock (_sessionStackLock)
        {
            sessions = SessionStack!.ToArray ();
        }

        // Preserve the outer-to-inner stop order even if a notification fails.
        foreach (SessionToken token in Enumerable.Reverse (sessions))
        {
            RunCollectingFailure (() => EndSession (token, force: true), ref failure);
        }

        // === 2. Close and dispose popovers owned by the application ===
        RunCollectingFailure (() => Popovers?.Dispose (), ref failure);
        Popovers = null;

        // === 3. Close and dispose tooltips owned by the application ===
        RunCollectingFailure (() => ToolTips?.Dispose (), ref failure);
        ToolTips = null;

        // === 4a. Clean up runnables ===
        // The caller is responsible for disposing TopRunnable.
        SessionStack?.Clear ();

#if DEBUG_IDISPOSABLE
        if (View.EnableDebugIDisposableAsserts && !ignoreDisposed && TopRunnableView is { } topRunnableView)
        {
            RunCollectingFailure (() => Debug.Assert (topRunnableView.WasDisposed, topRunnableView.ToDebugString ()), ref failure);
        }
#endif

        TopRunnable = null;

        // === 4b. Clean up the driver ===
        // Capture-and-null before cleanup so a competing Dispose does not dispose the same driver twice.
        IDriver? driver = Driver;
        Driver = null;

        if (driver is { })
        {
            driver.SizeChanged -= Driver_SizeChanged;
            driver.KeyDown -= Driver_KeyDown;
            driver.KeyUp -= Driver_KeyUp;
            driver.MouseEvent -= Driver_MouseEvent;
            RunCollectingFailure (driver.Dispose, ref failure);
        }

        // === 5. Clear run state ===
        Iteration = null;
        SessionBegun = null;
        SessionEnded = null;
        StopAfterFirstIteration = false;
        ClearScreenNextIteration = false;

        // === 6. Reset input systems ===
        // Dispose Keyboard and Mouse to unsubscribe from events. Both are lazy-initialized on next access.
        if (_keyboard is IDisposable keyboardDisposable)
        {
            RunCollectingFailure (keyboardDisposable.Dispose, ref failure);
        }

        _keyboard = null;

        if (_mouse is IDisposable mouseDisposable)
        {
            RunCollectingFailure (mouseDisposable.Dispose, ref failure);
        }

        _mouse = null;

        // === 7. Clear screen state ===
        ScreenChanged = null;

        // === 8. Reset initialization state ===
        Initialized = false;
        MainThreadId = null;
        ResetHasEndedSession ();

        // === 9. Unsubscribe from Application static property change events ===
        RunCollectingFailure (UnsubscribeApplicationEvents, ref failure);
        failure?.Throw ();
    }

    internal static void RunCollectingFailure (Action action, ref ExceptionDispatchInfo? failure)
    {
        try
        {
            action ();
        }
        catch (Exception error)
        {
            CaptureCleanupFailure (ref failure, error);
        }
    }

    private static void CaptureCleanupFailure (ref ExceptionDispatchInfo? failure, Exception error)
    {
        if (failure is null)
        {
            failure = ExceptionDispatchInfo.Capture (error);

            return;
        }

        Logging.Error ($"Additional failure during application cleanup: {error}");
    }

    /// <summary>
    ///     Raises the <see cref="InitializedChanged"/> event.
    /// </summary>
    internal void RaiseInitializedChanged (object sender, EventArgs<bool> e) => InitializedChanged?.Invoke (sender, e);

#if DEBUG
    /// <summary>
    ///     DEBUG ONLY: Asserts that an event has no remaining subscribers.
    /// </summary>
    /// <param name="eventName">The name of the event for diagnostic purposes.</param>
    /// <param name="eventDelegate">The event delegate to check.</param>
    private static void AssertNoEventSubscribers (string eventName, Delegate? eventDelegate)
    {
        if (eventDelegate is null)
        {
            return;
        }

        Delegate [] subscribers = eventDelegate.GetInvocationList ();

        if (subscribers.Length <= 0)
        {
            return;
        }
        string subscriberInfo = string.Join (", ", subscribers.Select (d => $"{d.Method.DeclaringType?.Name}.{d.Method.Name}"));

        Debug.Fail ($"Application.{eventName} has {subscribers.Length} remaining subscriber(s) after Shutdown: {subscriberInfo}");
    }
#endif

    private void OnForceDriverChanged (object? sender, ValueChangedEventArgs<string> e) => ForceDriver = e.NewValue;

    private void OnAppModelChanged (object? sender, ValueChangedEventArgs<AppModel> e) => AppModel = e.NewValue;

    private void OnForceInlinePositionChanged (object? sender, ValueChangedEventArgs<Point?> e) => ForceInlinePosition = e.NewValue;

    /// <summary>
    ///     Unsubscribes from Application static property change events.
    /// </summary>
    private void UnsubscribeApplicationEvents ()
    {
        Application.ForceDriverChanged -= OnForceDriverChanged;
        Application.AppModelChanged -= OnAppModelChanged;
        Application.ForceInlinePositionChanged -= OnForceInlinePositionChanged;
    }
}
