using Terminal.Gui.Tracing;

namespace ApplicationTests.Tracing;

public class TraceScopeTests
{
    // Claude Code - claude-opus-5-6
    [Fact]
    public void PushScope_DoesNotChangeCategoriesOfOtherFlows ()
    {
        using IDisposable scope = Trace.PushScope (TraceCategory.Draw);

        // Changes made in this context stay in it, as they do in a test that runs at the same time.
        ExecutionContext.Run (ExecutionContext.Capture ()!, _ => Trace.PushScope (TraceCategory.Command), null);

        Assert.Equal (TraceCategory.Draw, Trace.EnabledCategories);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void EnabledCategories_SetInsideScope_DoesNotChangeOtherFlows ()
    {
        using IDisposable scope = Trace.PushScope (TraceCategory.Draw);

        ExecutionContext.Run (ExecutionContext.Capture ()!, _ => Trace.EnabledCategories = TraceCategory.None, null);

        Assert.Equal (TraceCategory.Draw, Trace.EnabledCategories);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void Dispose_RestoresOuterScope ()
    {
        using IDisposable outer = Trace.PushScope (TraceCategory.Draw);

        using (Trace.PushScope (TraceCategory.Command))
        {
            Assert.Equal (TraceCategory.Command, Trace.EnabledCategories);
        }

        Assert.Equal (TraceCategory.Draw, Trace.EnabledCategories);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void Backend_NotSet_IsLoggingBackendOnlyWhileCategoriesAreEnabled ()
    {
        using IDisposable scope = Trace.PushScope (TraceCategory.None);

        Assert.IsType<NullBackend> (Trace.Backend);

        Trace.EnabledCategories = TraceCategory.Mouse;

        Assert.IsType<LoggingBackend> (Trace.Backend);

        Trace.EnabledCategories = TraceCategory.None;

        Assert.IsType<NullBackend> (Trace.Backend);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void Backend_NullBackendSetExplicitly_IsKeptWhenCategoriesAreEnabled ()
    {
        NullBackend backend = new ();
        using IDisposable scope = Trace.PushScope (TraceCategory.None, backend);

        Trace.EnabledCategories = TraceCategory.Mouse;

        Assert.Same (backend, Trace.Backend);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void PushScope_WithBackend_RestoresPreviousBackendOnDispose ()
    {
        ListBackend outerBackend = new ();
        using IDisposable outer = Trace.PushScope (TraceCategory.Draw, outerBackend);

        using (Trace.PushScope (TraceCategory.Mouse, new ListBackend ()))
        {
            Assert.NotSame (outerBackend, Trace.Backend);
        }

        Assert.Same (outerBackend, Trace.Backend);
    }
}
