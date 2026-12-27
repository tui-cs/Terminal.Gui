using UnitTests;

namespace ViewsTests;

/// <summary>
///     Tests that changing <see cref="Tabs.TabSide"/> after <see cref="Tabs"/> has been drawn gives the same tab borders
///     as creating it with that <see cref="Side"/>.
/// </summary>
[Trait ("Category", "Tabs")]
public class TabsSideChangeTests (ITestOutputHelper output) : TestDriverBase
{
    private const int SCREEN_WIDTH = 30;
    private const int SCREEN_HEIGHT = 20;

    public static TheoryData<Side, Side, int> SideChanges ()
    {
        TheoryData<Side, Side, int> data = [];

        foreach (Side from in Enum.GetValues<Side> ())
        {
            foreach (Side to in Enum.GetValues<Side> ())
            {
                if (from == to)
                {
                    continue;
                }

                for (var selected = 0; selected < 3; selected++)
                {
                    data.Add (from, to, selected);
                }
            }
        }

        return data;
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [MemberData (nameof (SideChanges))]
    public void ChangingTabSide_DrawsSameAsCreatedWithThatSide (Side from, Side to, int selected)
    {
        (View expectedSuperView, _) = CreateTabs (to, selected);
        string expected = Draw (expectedSuperView);

        (View superView, Tabs tabs) = CreateTabs (from, selected);
        Draw (superView);
        tabs.TabSide = to;
        string actual = Draw (superView);

        output.WriteLine ($"Expected:\n{expected}\nActual:\n{actual}");
        Assert.Equal (expected, actual);

        expectedSuperView.Dispose ();
        superView.Dispose ();
    }

    private static (View superView, Tabs tabs) CreateTabs (Side side, int selected)
    {
        IDriver driver = CreateTestDriver (SCREEN_WIDTH, SCREEN_HEIGHT);
        View superView = new () { Driver = driver, CanFocus = true, Width = Dim.Fill (), Height = Dim.Fill () };
        Tabs tabs = new () { Width = Dim.Fill (), Height = Dim.Fill (), TabSide = side };
        View [] pages = [new () { Title = "One" }, new () { Title = "Second" }, new () { Title = "T3" }];
        tabs.Add (pages);
        superView.Add (tabs);
        tabs.Value = pages [selected];

        // The user changes the side from inside Tabs, so the selected tab has focus.
        superView.SetFocus ();
        pages [selected].SetFocus ();
        Assert.True (pages [selected].HasFocus);
        Assert.Equal (pages [selected], tabs.Value);

        return (superView, tabs);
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
