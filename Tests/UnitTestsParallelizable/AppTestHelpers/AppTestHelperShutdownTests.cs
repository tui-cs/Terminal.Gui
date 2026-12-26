using AppTestHelpers;

namespace AppTestHelpersTests;

public class AppTestHelperShutdownTests
{
    // CoPilot - Grok 4.6
    /// <summary>
    ///     Regression for the macOS IntegrationTests NRE on #5657:
    ///     WaitIteration used ExternalCancellationTokenSource! during Stop/Dispose.
    ///     CleanupApplication can null that source before Finished is set.
    /// </summary>
    [Fact]
    public void WaitIteration_WhenExternalCancellationTokenSourceIsNull_DoesNotThrow ()
    {
        using AppTestHelper helper = new (DriverRegistry.Names.DOTNET);

        helper.ClearExternalCancellationTokenSourceForTests ();

        Exception? ex = Record.Exception (() => helper.WaitIteration ());

        Assert.Null (ex);
    }

    // Claude Code - claude-opus-5-6
    /// <summary>
    ///     Regression for #5585: the run task can dispose the application after WaitIteration has checked
    ///     that it is still running, so queueing the action must not throw.
    /// </summary>
    [Fact]
    public void TryInvoke_WhenHelperHasStopped_ReturnsFalse ()
    {
        using AppTestHelper helper = new (DriverRegistry.Names.DOTNET);
        helper.Stop ();

        Assert.False (helper.TryInvoke (_ => { }));
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void TryInvoke_WhenApplicationIsDisposedButHelperIsNotStopping_Throws ()
    {
        using AppTestHelper helper = new (DriverRegistry.Names.DOTNET);
        helper.App!.Dispose ();

        Assert.Throws<NotInitializedException> (() => helper.TryInvoke (_ => { }));
    }
}
