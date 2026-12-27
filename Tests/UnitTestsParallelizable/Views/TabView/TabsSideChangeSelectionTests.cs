using UnitTests;

namespace ViewsTests;

/// <summary>
///     Tests that the header of the selected tab is still visible after <see cref="Tabs.TabSide"/> changes.
/// </summary>
[Trait ("Category", "Tabs")]
public class TabsSideChangeSelectionTests (ITestOutputHelper output) : TestDriverBase
{
    private const int SCREEN_WIDTH = 50;
    private const int SCREEN_HEIGHT = 14;

    // Claude Code - claude-opus-5-6
    [Theory]
    [CombinatorialData]
    public void ChangingTabSide_ScrollsSelectedHeaderIntoView (Side from, Side to, [CombinatorialValues (0, 1, 2, 3)] int selected)
    {
        (View superView, Tabs tabs, View [] pages) = CreateTabs (from);
        superView.SetFocus ();
        pages [selected].SetFocus ();
        Draw (superView);

        tabs.TabSide = to;
        output.WriteLine (Draw (superView));

        Assert.Equal (pages [selected], tabs.Value);

        BorderView borderView = (BorderView)pages [selected].Border.View!;
        int visibleSize = to is Side.Top or Side.Bottom ? tabs.Viewport.Width : tabs.Viewport.Height;
        Assert.InRange (borderView.TabOffset, 0, visibleSize - borderView.EffectiveTabLength);

        superView.Dispose ();
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (Side.Right, Side.Top)]
    [InlineData (Side.Right, Side.Bottom)]
    [InlineData (Side.Left, Side.Top)]
    [InlineData (Side.Left, Side.Bottom)]
    public void ChangingTabSide_ResetsScroll_WhenAllHeadersFit (Side from, Side to)
    {
        (View superView, Tabs tabs, View [] pages) = CreateTabs (from);
        superView.SetFocus ();
        pages [^1].SetFocus ();
        Draw (superView);
        Assert.NotEqual (0, tabs.ScrollOffset);

        tabs.TabSide = to;
        output.WriteLine (Draw (superView));

        Assert.Equal (0, tabs.ScrollOffset);

        superView.Dispose ();
    }

    private static (View superView, Tabs tabs, View [] pages) CreateTabs (Side side)
    {
        IDriver driver = CreateTestDriver (SCREEN_WIDTH, SCREEN_HEIGHT);
        View superView = new () { Driver = driver, CanFocus = true, Width = Dim.Fill (), Height = Dim.Fill () };
        Tabs tabs = new () { Width = Dim.Fill (), Height = Dim.Fill (), TabSide = side };

        // All headers fit in the width, but not in the height
        View [] pages =
        [
            new () { Title = "First", Text = "page-a" },
            new () { Title = "Second", Text = "page-b" },
            new () { Title = "Third", Text = "page-c" },
            new () { Title = "Fourth", Text = "page-d" }
        ];
        tabs.Add (pages);
        superView.Add (tabs);

        return (superView, tabs, pages);
    }

    private static string Draw (View superView)
    {
        IDriver driver = superView.Driver!;
        driver.ClearContents ();
        driver.Clip = new Region (driver.Screen);
        superView.SetNeedsDraw ();
        superView.Layout ();
        superView.Draw ();

        return driver.ToString ()!;
    }
}
