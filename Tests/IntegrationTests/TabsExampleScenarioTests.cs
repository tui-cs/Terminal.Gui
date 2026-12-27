using System.Drawing;
using UICatalog.Scenarios;

namespace IntegrationTests;

/// <summary>
///     Regression coverage for issue #4915: the editors of the Tabs Example scenario covered the right and bottom borders
///     of <see cref="Tabs"/>.
/// </summary>
/// <remarks>
///     The scenario creates its own <see cref="IApplication"/>, so it can only be reached through the static
///     <see cref="Application"/> events.
/// </remarks>
public class TabsExampleScenarioTests (ITestOutputHelper output)
{
    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (80, 30)]
    [InlineData (100, 40)]
    [InlineData (120, 45)]
    [InlineData (160, 60)]
    public void Editors_DoNotCoverTabs (int screenWidth, int screenHeight)
    {
        Application.ResetState (true);

        IApplication? app = null;
        var iterationCount = 0;
        Rectangle? tabsFrame = null;
        Rectangle? adornmentsEditorFrame = null;
        Rectangle? viewportSettingsEditorFrame = null;

        TabsExample scenario = new ();
        Application.InstanceInitialized += OnInit;
        Application.InstanceDisposed += OnDisposed;
        Application.ForceDriver = DriverRegistry.Names.ANSI;

        try
        {
            scenario.Main ();
            scenario.Dispose ();
        }
        finally
        {
            Application.ForceDriver = string.Empty;
            Application.InstanceInitialized -= OnInit;
            Application.InstanceDisposed -= OnDisposed;
        }

        output.WriteLine ($"Tabs: {tabsFrame}, AdornmentsEditor: {adornmentsEditorFrame}, ViewportSettingsEditor: {viewportSettingsEditorFrame}");

        Assert.NotNull (tabsFrame);
        Assert.NotNull (adornmentsEditorFrame);
        Assert.NotNull (viewportSettingsEditorFrame);
        Assert.False (tabsFrame.Value.IsEmpty);
        Assert.False (tabsFrame.Value.IntersectsWith (adornmentsEditorFrame.Value), "AdornmentsEditor covers Tabs.");
        Assert.False (tabsFrame.Value.IntersectsWith (viewportSettingsEditorFrame.Value), "ViewportSettingsEditor covers Tabs.");

        return;

        void OnInit (object? _, EventArgs<IApplication> args)
        {
            app = args.Value;
            app.Driver!.SetScreenSize (screenWidth, screenHeight);
            app.Iteration += OnIteration;
        }

        void OnDisposed (object? _, EventArgs<IApplication> __)
        {
            app?.Iteration -= OnIteration;
        }

        void OnIteration (object? _, EventArgs<IApplication?> __)
        {
            iterationCount++;

            // Let the editors finish their layout
            if (iterationCount <= 5)
            {
                return;
            }

            View top = app!.TopRunnableView!;
            tabsFrame = top.SubViews.OfType<Tabs> ().Single ().Frame;
            adornmentsEditorFrame = top.SubViews.OfType<AdornmentsEditor> ().Single ().Frame;
            viewportSettingsEditorFrame = top.SubViews.OfType<ViewportSettingsEditor> ().Single ().Frame;
            app.RequestStop ();
        }
    }
}
