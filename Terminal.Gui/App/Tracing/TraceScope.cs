namespace Terminal.Gui.Tracing;

/// <summary>
///     Represents a disposable scope for tracing that automatically restores previous state.
///     Used by <see cref="Trace.PushScope"/> to provide scoped tracing configuration.
/// </summary>
internal sealed class TraceScope : IDisposable
{
    private readonly TraceCategory? _previousCategories;
    private readonly ITraceBackend? _previousBackend;

    /// <summary>
    ///     Initializes a new instance of the <see cref="TraceScope"/> class.
    /// </summary>
    /// <param name="categories">The trace categories to enable in this scope.</param>
    /// <param name="backend">Optional backend to use. If null, the scope uses the current <see cref="Trace.Backend"/>.</param>
    public TraceScope (TraceCategory categories, ITraceBackend? backend)
    {
        _previousCategories = Trace.GetScopeCategories ();
        _previousBackend = Trace.GetAsyncLocalBackend ();

        Trace.SetScopeCategories (categories);

        if (backend is { })
        {
            Trace.Backend = backend;
        }
    }

    /// <summary>
    ///     Restores the previous tracing state.
    /// </summary>
    public void Dispose ()
    {
        Trace.SetScopeCategories (_previousCategories);
        Trace.SetAsyncLocalBackend (_previousBackend);
    }
}
