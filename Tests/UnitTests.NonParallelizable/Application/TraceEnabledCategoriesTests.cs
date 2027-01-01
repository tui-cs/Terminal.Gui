using Terminal.Gui.Tracing;

namespace UnitTests.NonParallelizable.ApplicationTests;

/// <summary>Not parallelizable because these tests change the process-wide trace categories.</summary>
public class TraceEnabledCategoriesTests
{
    // Claude Code - claude-opus-5-6
    [Fact]
    public void EnabledCategories_SetOutsideScope_AppliesToOtherFlows ()
    {
        TraceCategory previous = Trace.EnabledCategories;

        try
        {
            ExecutionContext.Run (ExecutionContext.Capture ()!, _ => Trace.EnabledCategories = TraceCategory.Mouse, null);

            Assert.Equal (TraceCategory.Mouse, Trace.EnabledCategories);
        }
        finally
        {
            Trace.EnabledCategories = previous;
        }
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void PushScope_Dispose_ReturnsToProcessWideCategories ()
    {
        TraceCategory previous = Trace.EnabledCategories;

        try
        {
            using (Trace.PushScope (TraceCategory.Draw))
            {
                TraceSettings.Defaults.EnabledCategories = TraceCategory.Mouse;

                Assert.Equal (TraceCategory.Draw, Trace.EnabledCategories);
            }

            Assert.Equal (TraceCategory.Mouse, Trace.EnabledCategories);
        }
        finally
        {
            Trace.EnabledCategories = previous;
        }
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void Backend_CategoriesEnabledByConfiguration_IsLoggingBackend ()
    {
        TuiConfigurationBuilder builder = new (null, null, false) { RuntimeConfig = """{ "Trace": { "EnabledCategories": "Command,Mouse" } }""" };

        try
        {
            builder.ApplyToStaticFacades ();

            Assert.Equal (TraceCategory.Command | TraceCategory.Mouse, Trace.EnabledCategories);
            Assert.IsType<LoggingBackend> (Trace.Backend);
        }
        finally
        {
            TuiConfigurationBuilder.Shared.ApplyToStaticFacades ();
        }
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void Backend_CategoriesEnabledByAnotherFlow_IsLoggingBackend ()
    {
        TraceCategory previous = Trace.EnabledCategories;

        try
        {
            ExecutionContext.Run (ExecutionContext.Capture ()!, _ => Trace.EnabledCategories = TraceCategory.Mouse, null);

            Assert.IsType<LoggingBackend> (Trace.Backend);
        }
        finally
        {
            Trace.EnabledCategories = previous;
        }
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void Backend_CategoriesEnabledWhileScopeIsOpen_IsLoggingBackendAfterDispose ()
    {
        TraceCategory previous = Trace.EnabledCategories;

        try
        {
            using (Trace.PushScope (TraceCategory.Draw))
            {
                TraceSettings.Defaults.EnabledCategories = TraceCategory.Mouse;
            }

            Assert.IsType<LoggingBackend> (Trace.Backend);
        }
        finally
        {
            Trace.EnabledCategories = previous;
        }
    }
}
