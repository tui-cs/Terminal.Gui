namespace ViewBaseTests.Keyboard;

/// <summary>
///     Tests that pressing a <see cref="View.HotKey"/> shared by several views cycles focus through all of them.
/// </summary>
[Trait ("Category", "Input")]
public class SharedHotKeyTests
{
    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (2)]
    [InlineData (3)]
    [InlineData (4)]
    public void HotKey_SharedBySiblings_CyclesThroughAll (int count)
    {
        View [] views = [.. Enumerable.Range (0, count).Select (i => CreateView ($"{i}"))];

        AssertCycles (views, views);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void HotKey_SharedAcrossSuperViews_CyclesThroughAll ()
    {
        View [] views = [CreateView ("a0"), CreateView ("a1"), CreateView ("b0"), CreateView ("b1")];
        View groupA = new () { Id = "groupA", CanFocus = true };
        View groupB = new () { Id = "groupB", CanFocus = true };
        groupA.Add (views [0], views [1]);
        groupB.Add (views [2], views [3]);

        AssertCycles ([groupA, groupB], views);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void HotKey_Shared_SkipsHiddenAndDisabledViews ()
    {
        View [] views = [.. Enumerable.Range (0, 5).Select (i => CreateView ($"{i}"))];
        views [1].Visible = false;
        views [3].Enabled = false;

        AssertCycles (views, [views [0], views [2], views [4]]);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void HotKey_SharedByLabels_CyclesThroughNextViews ()
    {
        View [] targets = [.. Enumerable.Range (0, 3).Select (i => new View { Id = $"{i}", CanFocus = true })];
        List<View> subViews = [];

        foreach (View target in targets)
        {
            subViews.Add (new Label { Text = "_Test" });
            subViews.Add (target);
        }

        AssertCycles (subViews, targets);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void HotKey_Shared_FocusedViewHandlingKeyDown_KeepsKey ()
    {
        View first = CreateView ("0");
        View second = CreateView ("1");
        var kept = 0;

        first.KeyDown += (_, key) =>
                         {
                             if (key != Key.T.WithAlt)
                             {
                                 return;
                             }

                             kept++;
                             key.Handled = true;
                         };

        List<string> focused = PressHotKey ([first, second], 3);

        Assert.Equal (["0", "0", "0"], focused);
        Assert.Equal (2, kept);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void HotKey_Shared_FocusedViewWithKeyBinding_KeepsKey ()
    {
        View first = CreateView ("0");
        View second = CreateView ("1");
        first.KeyBindings.Add (Key.T.WithAlt, Command.Accept);
        var accepted = 0;

        first.Accepting += (_, e) =>
                           {
                               accepted++;
                               e.Handled = true;
                           };

        List<string> focused = PressHotKey ([first, second], 3);

        Assert.Equal (["0", "0", "0"], focused);
        Assert.Equal (2, accepted);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void HotKey_Shared_EachPressInvokesOneView ()
    {
        View [] views = [CreateView ("0"), CreateView ("1"), CreateView ("2")];
        List<string> invoked = [];

        foreach (View view in views)
        {
            view.HotKeyCommand += (_, _) => invoked.Add (view.Id);
        }

        PressHotKey (views, 5);

        Assert.Equal (["0", "1", "2", "0", "1"], invoked);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void HotKey_Shared_ViewsThatCannotFocus_DoNotBlockCycle ()
    {
        View [] views = [CreateView ("0"), CreateView ("1"), CreateView ("2"), CreateView ("3")];
        views [1].CanFocus = false;
        views [2].CanFocus = false;
        List<string> invoked = [];

        foreach (View view in views)
        {
            view.HotKeyCommand += (_, _) => invoked.Add (view.Id);
        }

        PressHotKey (views, 6);

        Assert.Equal (["0", "1", "2", "3", "0", "1"], invoked);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void HotKey_Shared_ViewThatDeclines_IsAskedOnceAndSkipped ()
    {
        View [] views = [CreateView ("0"), CreateView ("1"), CreateView ("2")];
        var asked = 0;

        views [1].HandlingHotKey += (_, e) =>
                                    {
                                        asked++;
                                        e.Handled = true;
                                    };

        List<string> focused = PressHotKey (views, 2);

        Assert.Equal (["0", "2"], focused);
        Assert.Equal (1, asked);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void HotKey_AllDecline_EachIsAskedOnce ()
    {
        View group = new () { Id = "group", CanFocus = true };
        View [] views = [CreateView ("0"), CreateView ("1")];
        group.Add (views);
        List<string> asked = [];

        foreach (View view in views)
        {
            view.HandlingHotKey += (_, e) =>
                                   {
                                       asked.Add (view.Id);
                                       e.Handled = true;
                                   };
        }

        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        using Runnable runnable = new ();
        runnable.Add (group);
        app.Begin (runnable);
        views [0].SetFocus ();

        app.Keyboard.RaiseKeyDownEvent (Key.T.WithAlt);

        Assert.Equal (["1", "0"], asked);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void HotKey_Unique_InvokesSameViewEachTime ()
    {
        CheckBox checkBox = new () { Id = "0", Title = "_Test" };
        View unrelated = new () { Id = "1", Title = "_Other", CanFocus = true };

        PressHotKey ([checkBox, unrelated], 3);

        Assert.Equal (CheckState.Checked, checkBox.Value);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void HotKey_SharedWithTextField_TypingLetterDoesNotCycle ()
    {
        TextField textField = new () { Id = "0", Title = "_Test", Width = 10 };
        View second = CreateView ("1");

        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        using Runnable runnable = new ();
        runnable.Add (textField, second);
        app.Begin (runnable);
        textField.SetFocus ();

        app.Keyboard.RaiseKeyDownEvent (Key.T);

        Assert.True (textField.HasFocus);
        Assert.Equal ("t", textField.Text);

        app.Keyboard.RaiseKeyDownEvent (Key.T.WithAlt);

        Assert.True (second.HasFocus);
        Assert.Equal ("t", textField.Text);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void HotKey_SharedWithMenuBarItem_CyclesAfterMenuCloses ()
    {
        MenuBarItem menuBarItem = new ("_Test", [new MenuItem { Title = "_New" }]);
        MenuBar menuBar = new ([menuBarItem]);
        View [] views = [CreateView ("0"), CreateView ("1")];

        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        using Runnable runnable = new ();
        View other = new () { Id = "other", CanFocus = true };
        runnable.Add (menuBar, other);
        runnable.Add (views);
        app.Begin (runnable);
        other.SetFocus ();

        app.Keyboard.RaiseKeyDownEvent (Key.T.WithAlt);
        Assert.Equal ("0", runnable.MostFocused?.Id);
        app.Keyboard.RaiseKeyDownEvent (Key.T.WithAlt);
        Assert.Equal ("1", runnable.MostFocused?.Id);

        app.Keyboard.RaiseKeyDownEvent (Key.T.WithAlt);
        Assert.True (menuBarItem.PopoverMenuOpen);

        // The same hotkey closes the open menu
        app.Keyboard.RaiseKeyDownEvent (Key.T.WithAlt);
        Assert.False (menuBarItem.PopoverMenuOpen);
        Assert.Equal ("1", runnable.MostFocused?.Id);

        // The menu doesn't trap the hotkey
        app.Keyboard.RaiseKeyDownEvent (Key.T.WithAlt);
        Assert.False (menuBarItem.PopoverMenuOpen);
        Assert.Equal ("0", runnable.MostFocused?.Id);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void HotKey_SharedWithMenuItem_FocusInMenu_SelectsMenuItem ()
    {
        MenuItem test = new () { Id = "item", Title = "_Test" };
        MenuItem open = new () { Id = "open", Title = "_Open" };
        Menu menu = new ([test, open]);
        View outside = CreateView ("outside");
        List<string> invoked = [];
        test.HotKeyCommand += (_, _) => invoked.Add (test.Id);
        outside.HotKeyCommand += (_, _) => invoked.Add (outside.Id);

        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        using Runnable runnable = new ();
        runnable.Add (menu, outside);
        app.Begin (runnable);
        open.SetFocus ();
        Assert.True (open.HasFocus);

        app.Keyboard.RaiseKeyDownEvent (Key.T.WithAlt);

        Assert.Equal (["item"], invoked);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void HotKey_Shared_WithoutAlt_DoesNotCycle ()
    {
        View first = CreateView ("0");
        View second = CreateView ("1");

        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        using Runnable runnable = new ();
        runnable.Add (first, second);
        app.Begin (runnable);
        first.SetFocus ();

        app.Keyboard.RaiseKeyDownEvent (Key.T);

        Assert.True (first.HasFocus);
    }

    private static View CreateView (string id) => new () { Id = id, Title = "_Test", CanFocus = true };

    /// <summary>Presses the hotkey for two full rounds and checks which view gets focus each time.</summary>
    private static void AssertCycles (IEnumerable<View> subViews, View [] expected)
    {
        List<string> focused = PressHotKey (subViews, expected.Length * 2);

        Assert.Equal ([.. expected.Concat (expected).Select (v => v.Id)], focused);
    }

    /// <summary>Presses the hotkey <paramref name="count"/> times and returns the id of the focused view after each press.</summary>
    private static List<string> PressHotKey (IEnumerable<View> subViews, int count)
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        using Runnable runnable = new ();

        // Starts with focus, and doesn't use the hotkey
        View other = new () { Id = "other", CanFocus = true };
        runnable.Add (other);
        runnable.Add ([.. subViews]);
        app.Begin (runnable);
        other.SetFocus ();

        List<string> focused = [];

        for (var i = 0; i < count; i++)
        {
            app.Keyboard.RaiseKeyDownEvent (Key.T.WithAlt);
            focused.Add (runnable.MostFocused?.Id ?? "none");
        }

        return focused;
    }
}
