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
}
