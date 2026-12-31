namespace Terminal.Gui.App;

/// <summary>
///     Represents a running session created by <see cref="IApplication.Begin(IRunnable)"/>.
///     Wraps an <see cref="IRunnable"/> instance and is stored in <see cref="IApplication.SessionStack"/>.
/// </summary>
public class SessionToken
{
    private static long _nextId;

    internal SessionToken (IRunnable runnable) => Runnable = runnable;

    /// <summary>Gets a process-unique identity for this session, including after it ends.</summary>
    /// <remarks>Thread-affinity diagnostics include this identity so callers can correlate it with their session tokens.</remarks>
    public long Id { get; } = Interlocked.Increment (ref _nextId);

    /// <summary>
    ///     Gets or sets the runnable associated with this session.
    ///     Set to <see langword="null"/> by <see cref="IApplication.End(SessionToken)"/> when the session completes.
    /// </summary>
    public IRunnable? Runnable { get; internal set; }

    // Protected by the application's session stack lock. A reset can require completion
    // while the End claim is held by a cancellable notification on another thread.
    internal bool EndClaimed { get; set; }
    internal bool EndRequired { get; set; }

    private bool _isDispatchClosed;

    /// <summary>Whether this session has stopped accepting and running owned dispatches.</summary>
    internal bool IsDispatchClosed
    {
        get => Volatile.Read (ref _isDispatchClosed);
        set => Volatile.Write (ref _isDispatchClosed, value);
    }

    /// <summary>Whether owned dispatches may start: the session is running and has not begun to end.</summary>
    internal bool IsDispatchActive => !IsDispatchClosed && Runnable is { IsRunning: true };

    /// <summary>
    ///     The result of the session. Typically set by the runnable in <see langword="IRunnable.IsRunningChanged"/>
    /// </summary>
    public object? Result { get; set; }
}
