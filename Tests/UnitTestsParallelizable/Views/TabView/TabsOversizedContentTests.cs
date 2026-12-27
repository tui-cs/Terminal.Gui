using UnitTests;

namespace ViewsTests;

/// <summary>
///     Tests that the tab headers of <see cref="Tabs"/> are not affected by content that is larger than the tab's Viewport.
/// </summary>
public class TabsOversizedContentTests (ITestOutputHelper output) : TestDriverBase
{
    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (Side.Top)]
    [InlineData (Side.Bottom)]
    [InlineData (Side.Left)]
    [InlineData (Side.Right)]
    public void OversizedContent_DrawsSameHeadersAsFittingContent (Side side)
    {
        string fitting = DrawTabs (side, 1);
        string oversized = DrawTabs (side, 40);

        output.WriteLine ($"Fitting:\n{fitting}\n\nOversized:\n{oversized}");

        Assert.Equal (fitting, oversized);
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (Side.Top, 1)]
    [InlineData (Side.Top, 40)]
    [InlineData (Side.Bottom, 1)]
    [InlineData (Side.Bottom, 40)]
    [InlineData (Side.Left, 1)]
    [InlineData (Side.Left, 40)]
    [InlineData (Side.Right, 1)]
    [InlineData (Side.Right, 40)]
    public void ClickingHeader_SelectsTab (Side side, int contentSize)
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        app.Driver!.SetScreenSize (20, 12);

        using Runnable runnable = new () { Width = Dim.Fill (), Height = Dim.Fill () };
        Tabs tabs = CreateTabs (side, contentSize);
        runnable.Add (tabs);
        SessionToken token = app.Begin (runnable)!;
        app.LayoutAndDraw ();

        View tab2 = tabs.TabCollection.ElementAt (1);
        Point title = FindTitle (side, 1);
        app.InjectSequence (InputInjectionExtensions.LeftButtonClick (title));

        Assert.Same (tab2, tabs.Value);

        app.End (token);
    }

    private static Tabs CreateTabs (Side side, int contentSize)
    {
        Tabs tabs = new () { Width = Dim.Fill (), Height = Dim.Fill (), TabSide = side };
        View tab1 = new () { Title = "T1" };
        tab1.Add (new View { Width = contentSize, Height = contentSize });
        tabs.Add (tab1, new View { Title = "T2" }, new View { Title = "T3" });
        tabs.Value = tab1;

        return tabs;
    }

    // With a depth of 3 and shared edges, each two-letter header starts 3 cells after the previous one.
    private static Point FindTitle (Side side, int index)
    {
        int along = 1 + index * 3;

        return side switch
               {
                   Side.Top => new Point (along, 1),
                   Side.Bottom => new Point (along, 10),
                   Side.Left => new Point (1, along),
                   _ => new Point (18, along)
               };
    }

    private string DrawTabs (Side side, int contentSize)
    {
        IDriver driver = CreateTestDriver (20, 12);
        using View superView = new () { Driver = driver, CanFocus = true, Width = Dim.Fill (), Height = Dim.Fill () };
        superView.Add (CreateTabs (side, contentSize));
        superView.Layout ();
        superView.Draw ();

        return driver.ToString ()!;
    }
}
