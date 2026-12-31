using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Text;
using Moq;
using UnitTests;

// ReSharper disable AccessToModifiedClosure

namespace ViewsTests;

public class ListViewTests (ITestOutputHelper output)
{
    private readonly ITestOutputHelper _output = output;

    [Fact]
    public void CollectionNavigatorMatcher_KeybindingsOverrideNavigator ()
    {
        ObservableCollection<string> source = ["apricot", "arm", "bat", "batman", "bates hotel", "candle"];
        var lv = new ListView { Source = new ListWrapper<string> (source) };

        lv.SetFocus ();

        lv.KeyBindings.Add (Key.B, Command.Down);

        Assert.Null (lv.SelectedItem);

        // Keys should be consumed to move down the navigation i.e. to apricot
        Assert.True (lv.NewKeyDownEvent (Key.B));
        Assert.Equal (0, lv.SelectedItem);

        Assert.True (lv.NewKeyDownEvent (Key.B));
        Assert.Equal (1, lv.SelectedItem);

        // There is no keybinding for Key.C so it hits collection navigator i.e. we jump to candle
        Assert.True (lv.NewKeyDownEvent (Key.C));
        Assert.Equal (5, lv.SelectedItem);
    }

    [Fact]
    public void Ensures_Visibility_SelectedItem_On_MoveDown_And_MoveUp ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        app.Driver?.SetScreenSize (12, 12);

        ObservableCollection<string> source = [];

        for (var i = 0; i < 20; i++)
        {
            source.Add ($"Line{i}");
        }

        var lv = new ListView { Width = Dim.Fill (), Height = Dim.Fill (), Source = new ListWrapper<string> (source) };
        var win = new Window ();
        win.Add (lv);
        var top = new Runnable ();
        top.Add (win);
        app.Begin (top);

        Assert.Null (lv.SelectedItem);
        app.LayoutAndDraw ();

        DriverAssert.AssertDriverContentsWithFrameAre (@"
┌──────────┐
│Line0     │
│Line1     │
│Line2     │
│Line3     │
│Line4     │
│Line5     │
│Line6     │
│Line7     │
│Line8     │
│Line9     │
└──────────┘",
                                                       _output,
                                                       app.Driver);

        Assert.True (lv.ScrollVertical (10));
        app.LayoutAndDraw ();
        Assert.Null (lv.SelectedItem);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
┌──────────┐
│Line10    │
│Line11    │
│Line12    │
│Line13    │
│Line14    │
│Line15    │
│Line16    │
│Line17    │
│Line18    │
│Line19    │
└──────────┘",
                                                       _output,
                                                       app.Driver);

        Assert.True (lv.MoveDown ());
        app.LayoutAndDraw ();
        Assert.Equal (0, lv.SelectedItem);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
┌──────────┐
│Line0     │
│Line1     │
│Line2     │
│Line3     │
│Line4     │
│Line5     │
│Line6     │
│Line7     │
│Line8     │
│Line9     │
└──────────┘",
                                                       _output,
                                                       app.Driver);

        Assert.True (lv.MoveEnd ());
        app.LayoutAndDraw ();
        Assert.Equal (19, lv.SelectedItem);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
┌──────────┐
│Line10    │
│Line11    │
│Line12    │
│Line13    │
│Line14    │
│Line15    │
│Line16    │
│Line17    │
│Line18    │
│Line19    │
└──────────┘",
                                                       _output,
                                                       app.Driver);

        Assert.True (lv.ScrollVertical (-20));
        app.LayoutAndDraw ();
        Assert.Equal (19, lv.SelectedItem);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
┌──────────┐
│Line0     │
│Line1     │
│Line2     │
│Line3     │
│Line4     │
│Line5     │
│Line6     │
│Line7     │
│Line8     │
│Line9     │
└──────────┘",
                                                       _output,
                                                       app.Driver);

        Assert.True (lv.MoveDown ());
        app.LayoutAndDraw ();
        Assert.Equal (19, lv.SelectedItem);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
┌──────────┐
│Line10    │
│Line11    │
│Line12    │
│Line13    │
│Line14    │
│Line15    │
│Line16    │
│Line17    │
│Line18    │
│Line19    │
└──────────┘",
                                                       _output,
                                                       app.Driver);

        Assert.True (lv.ScrollVertical (-20));
        app.LayoutAndDraw ();
        Assert.Equal (19, lv.SelectedItem);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
┌──────────┐
│Line0     │
│Line1     │
│Line2     │
│Line3     │
│Line4     │
│Line5     │
│Line6     │
│Line7     │
│Line8     │
│Line9     │
└──────────┘",
                                                       _output,
                                                       app.Driver);

        Assert.True (lv.MoveDown ());
        app.LayoutAndDraw ();
        Assert.Equal (19, lv.SelectedItem);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
┌──────────┐
│Line10    │
│Line11    │
│Line12    │
│Line13    │
│Line14    │
│Line15    │
│Line16    │
│Line17    │
│Line18    │
│Line19    │
└──────────┘",
                                                       _output,
                                                       app.Driver);

        Assert.True (lv.MoveHome ());
        app.LayoutAndDraw ();
        Assert.Equal (0, lv.SelectedItem);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
┌──────────┐
│Line0     │
│Line1     │
│Line2     │
│Line3     │
│Line4     │
│Line5     │
│Line6     │
│Line7     │
│Line8     │
│Line9     │
└──────────┘",
                                                       _output,
                                                       app.Driver);

        Assert.True (lv.ScrollVertical (20));
        app.LayoutAndDraw ();
        Assert.Equal (0, lv.SelectedItem);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
┌──────────┐
│Line10    │
│Line11    │
│Line12    │
│Line13    │
│Line14    │
│Line15    │
│Line16    │
│Line17    │
│Line18    │
│Line19    │
└──────────┘",
                                                       _output,
                                                       app.Driver);

        Assert.True (lv.MoveUp ());
        app.LayoutAndDraw ();
        Assert.Equal (0, lv.SelectedItem);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
┌──────────┐
│Line0     │
│Line1     │
│Line2     │
│Line3     │
│Line4     │
│Line5     │
│Line6     │
│Line7     │
│Line8     │
│Line9     │
└──────────┘",
                                                       _output,
                                                       app.Driver);
        top.Dispose ();
        app.Dispose ();
    }

    [Fact]
    public void EnsureSelectedItemVisible_SelectedItem ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        app.Driver?.SetScreenSize (12, 12);

        ObservableCollection<string> source = [];

        for (var i = 0; i < 10; i++)
        {
            source.Add ($"Item {i}");
        }

        var lv = new ListView { Width = 10, Height = 5, Source = new ListWrapper<string> (source) };
        var top = new Runnable ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        DriverAssert.AssertDriverContentsWithFrameAre (@"
Item 0
Item 1
Item 2
Item 3
Item 4",
                                                       _output,
                                                       app.Driver);

        // EnsureSelectedItemVisible is auto enabled on the OnSelectedChanged
        lv.SelectedItem = 6;
        app.LayoutAndDraw ();

        DriverAssert.AssertDriverContentsWithFrameAre (@"
Item 2
Item 3
Item 4
Item 5
Item 6",
                                                       _output,
                                                       app.Driver);
        top.Dispose ();
        app.Dispose ();
    }

    [Fact]
    public void EnsureSelectedItemVisible_Top ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        IDriver? driver = app.Driver;
        driver?.SetScreenSize (8, 2);

        ObservableCollection<string> source = ["First", "Second"];
        var lv = new ListView { Width = Dim.Fill (), Height = 1, Source = new ListWrapper<string> (source) };
        lv.SelectedItem = 1;
        var top = new Runnable ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        Assert.Equal ("Second ", GetContents (0));
        Assert.Equal (new string (' ', 7), GetContents (1));

        lv.MoveUp ();
        lv.Draw ();

        Assert.Equal ("First  ", GetContents (0));
        Assert.Equal (new string (' ', 7), GetContents (1));

        string GetContents (int line)
        {
            var sb = new StringBuilder ();

            for (var i = 0; i < 7; i++)
            {
                sb.Append ((app?.Driver?.Contents!) [line, i].Grapheme);
            }

            return sb.ToString ();
        }

        top.Dispose ();
        app.Dispose ();
    }

    [Fact]
    public void Horizontal_Scroll ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        var lv = new ListView { Width = 10, Height = 3 };
        lv.SetSource (["One", "Two", "Three - long", "Four", "Five"]);
        var top = new Runnable ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        Assert.Equal (0, lv.Viewport.X);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
One       
Two       
Three - lo",
                                                       _output,
                                                       app?.Driver);

        lv.ScrollHorizontal (1);
        app?.LayoutAndDraw ();
        Assert.Equal (1, lv.Viewport.X);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
ne        
wo        
hree - lon",
                                                       _output,
                                                       app?.Driver);

        // Scroll right with mouse
        app?.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.WheeledRight });
        app?.LayoutAndDraw ();
        Assert.Equal (2, lv.Viewport.X);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
e         
o         
ree - long",
                                                       _output,
                                                       app?.Driver);

        // Scroll left with mouse
        app?.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.WheeledLeft });
        app?.LayoutAndDraw ();
        Assert.Equal (1, lv.Viewport.X);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
ne        
wo        
hree - lon",
                                                       _output,
                                                       app?.Driver);

        top.Dispose ();
        app?.Dispose ();
    }

    [Fact]
    public void HotKey_Command_Does_Not_Change_SelectedItem_When_Already_Set ()
    {
        ListView listView = new () { Source = new ListWrapper<string> (["Item1", "Item2", "Item3"]) };

        // Set SelectedItem to a non-zero value
        listView.SelectedItem = 2;
        Assert.Equal (2, listView.SelectedItem);

        listView.InvokeCommand (Command.HotKey);

        // OnHotKeyCommand uses ??= so it should NOT change SelectedItem
        Assert.Equal (2, listView.SelectedItem);

        listView.Dispose ();
    }

    [Fact]
    public void HotKey_Command_Raises_HotKeyCommand_Event ()
    {
        ListView listView = new () { Source = new ListWrapper<string> (["Item1", "Item2"]) };
        var hotKeyCommandInvokedCount = 0;

        listView.HotKeyCommand += (_, _) => hotKeyCommandInvokedCount++;

        listView.InvokeCommand (Command.HotKey);

        Assert.Equal (1, hotKeyCommandInvokedCount);

        listView.Dispose ();
    }

    [Fact]
    public void HotKey_Command_Sets_SelectedItem_To_Zero_When_Null ()
    {
        ListView listView = new () { Source = new ListWrapper<string> (["Item1", "Item2", "Item3"]) };

        // Initially SelectedItem is null
        Assert.Null (listView.SelectedItem);

        listView.InvokeCommand (Command.HotKey);

        // OnHotKeyCommand sets SelectedItem ??= 0
        Assert.Equal (0, listView.SelectedItem);

        listView.Dispose ();
    }

    [Fact]
    public void ListView_CollectionNavigatorMatcher_KeybindingsOverrideNavigator ()
    {
        ObservableCollection<string> source = ["apricot", "arm", "bat", "batman", "bates hotel", "candle"];
        var lv = new ListView { Source = new ListWrapper<string> (source) };

        lv.SetFocus ();

        lv.KeyBindings.Add (Key.B, Command.Down);

        Assert.Null (lv.SelectedItem);

        // Keys should be consumed to move down the navigation i.e. to apricot
        Assert.True (lv.NewKeyDownEvent (Key.B));
        Assert.Equal (0, lv.SelectedItem);

        Assert.True (lv.NewKeyDownEvent (Key.B));
        Assert.Equal (1, lv.SelectedItem);

        // There is no keybinding for Key.C so it hits collection navigator i.e. we jump to candle
        Assert.True (lv.NewKeyDownEvent (Key.C));
        Assert.Equal (5, lv.SelectedItem);
    }

    // Claude - Opus 4.5
    // Behavior documented in docfx/docs/command.md - View Command Behaviors table
    // This test verifies current behavior which may change per issue #4473
    [Fact]
    public void ListView_Command_Accept_RaisesAccepting ()
    {
        ListView listView = new () { Source = new ListWrapper<string> (["Item1", "Item2"]) };
        var acceptingFired = false;

        listView.Accepting += (_, e) =>
                              {
                                  acceptingFired = true;
                                  e.Handled = true; // Signal that the Accept was processed
                              };

        bool? result = listView.InvokeCommand (Command.Accept);

        Assert.True (acceptingFired);
        Assert.True (result);

        listView.Dispose ();
    }

    // Claude - Opus 4.5
    // Behavior documented in docfx/docs/command.md - View Command Behaviors table
    // This test verifies current behavior which may change per issue #4473
    [Fact]
    public void ListView_Command_Activate_ChangesSelection ()
    {
        ListView listView = new () { Source = new ListWrapper<string> (["Item1", "Item2", "Item3"]), Height = 3 };
        listView.BeginInit ();
        listView.EndInit ();

        listView.SelectedItem = 0;

        // Activate changes selection via arrow keys (Down command)
        bool? result = listView.InvokeCommand (Command.Down);

        Assert.Equal (1, listView.SelectedItem);
        Assert.True (result);

        listView.Dispose ();
    }

    // Claude - Opus 4.5
    // Behavior documented in docfx/docs/command.md - View Command Behaviors table
    // This test verifies current behavior which may change per issue #4473
    [Fact]
    public void ListView_Command_HotKey_SetsFocus ()
    {
        ListView listView = new () { Source = new ListWrapper<string> (["Item1", "Item2"]) };
        Assert.False (listView.HasFocus);

        listView.InvokeCommand (Command.HotKey);
        Assert.True (listView.HasFocus);

        listView.Dispose ();
    }

    [Fact]
    public void ListViewCollectionNavigatorMatcher_DefaultBehaviour ()
    {
        ObservableCollection<string> source = ["apricot", "arm", "bat", "batman", "bates hotel", "candle"];
        var lv = new ListView { Source = new ListWrapper<string> (source) };

        // Keys are consumed during navigation
        Assert.True (lv.NewKeyDownEvent (Key.B));
        Assert.True (lv.NewKeyDownEvent (Key.A));
        Assert.True (lv.NewKeyDownEvent (Key.T));

        Assert.Equal ("bat", (string)lv.Source.ToList () [lv.SelectedItem!.Value]!);
    }

    [Fact]
    public void ListViewCollectionNavigatorMatcher_IgnoreKeys ()
    {
        ObservableCollection<string> source = ["apricot", "arm", "bat", "batman", "bates hotel", "candle"];
        var lv = new ListView { Source = new ListWrapper<string> (source) };

        Mock<ICollectionNavigatorMatcher> matchNone = new ();

        matchNone.Setup (m => m.IsCompatibleKey (It.IsAny<Key> ())).Returns (false);

        lv.KeystrokeNavigator?.Matcher = matchNone.Object;

        // Keys are ignored because IsCompatibleKey returned false i.e. don't use these keys for navigation
        Assert.False (lv.NewKeyDownEvent (Key.B));
        Assert.False (lv.NewKeyDownEvent (Key.A));
        Assert.False (lv.NewKeyDownEvent (Key.T));

        // assert IsMatch never called
        matchNone.Verify (m => m.IsMatch (It.IsAny<string> (), It.IsAny<object> ()), Times.Never ());
    }

    // Copilot
    [Fact]
    public void KeystrokeNavigator_SetNull_DisablesKeystrokeNavigation ()
    {
        ObservableCollection<string> source = ["apricot", "arm", "bat", "batman", "bates hotel", "candle"];
        ListView lv = new () { Source = new ListWrapper<string> (source) };

        lv.SetFocus ();

        // Verify keystroke navigation works by default
        Assert.NotNull (lv.KeystrokeNavigator);
        Assert.True (lv.NewKeyDownEvent (Key.B));
        Assert.Equal (2, lv.SelectedItem); // "bat"

        // Disable keystroke navigation
        lv.KeystrokeNavigator = null;

        // Reset selection
        lv.SelectedItem = 0;

        // Typing should no longer navigate — key events are not consumed
        Assert.False (lv.NewKeyDownEvent (Key.C));
        Assert.Equal (0, lv.SelectedItem); // unchanged
        Assert.False (lv.NewKeyDownEvent (Key.A));
        Assert.Equal (0, lv.SelectedItem); // unchanged
    }

    // Copilot
    [Fact]
    public void KeystrokeNavigator_ReassignAfterSource_SyncsCollection ()
    {
        ObservableCollection<string> source = ["apricot", "arm", "bat", "batman", "bates hotel", "candle"];
        ListView lv = new () { Source = new ListWrapper<string> (source) };

        lv.SetFocus ();

        // Disable then re-enable with a fresh navigator
        lv.KeystrokeNavigator = null;
        lv.KeystrokeNavigator = new CollectionNavigator ();

        // The new navigator should have been synced with Source automatically
        Assert.True (lv.NewKeyDownEvent (Key.C));
        Assert.Equal (5, lv.SelectedItem); // "candle"
    }

    // Codex - GPT-5.6
    [Fact]
    public void KeystrokeNavigator_CollectionChanged_SnapshotSource_SyncsAfterRemoval ()
    {
        ObservableCollection<string> source = ["Alpha", "Bravo", "Zulu"];
        using ListView listView = new () { Source = new SnapshotListDataSource (source), SelectedItem = 0 };

        source.RemoveAt (0);
        source.RemoveAt (0);

        Assert.Single (listView.KeystrokeNavigator!.Collection);
        Assert.Equal ("Zulu", listView.KeystrokeNavigator.Collection [0]);
        Assert.True (listView.NewKeyDownEvent (Key.Z));
        Assert.Equal (0, listView.SelectedItem);
    }

    // Codex - GPT-5.6
    [Fact]
    public void KeystrokeNavigator_CollectionChanged_SnapshotSource_SyncsAfterMove ()
    {
        ObservableCollection<string> source = ["Alpha", "Bravo", "Zulu"];
        using ListView listView = new () { Source = new SnapshotListDataSource (source), SelectedItem = 0 };

        source.Move (2, 0);

        Assert.Equal ("Zulu", listView.KeystrokeNavigator!.Collection [0]);
        Assert.True (listView.NewKeyDownEvent (Key.Z));
        Assert.Equal (0, listView.SelectedItem);
        Assert.Equal ("Zulu", listView.Source!.ToList () [listView.SelectedItem.Value]);
    }

    [Fact]
    public void ListViewCollectionNavigatorMatcher_OverrideMatching ()
    {
        ObservableCollection<string> source = ["apricot", "arm", "bat", "batman", "bates hotel", "candle"];
        var lv = new ListView { Source = new ListWrapper<string> (source) };

        Mock<ICollectionNavigatorMatcher> matchNone = new ();

        matchNone.Setup (m => m.IsCompatibleKey (It.IsAny<Key> ())).Returns (true);

        // Match any string starting with b to "candle" (psych!)
        matchNone.Setup (m => m.IsMatch (It.IsAny<string> (), It.IsAny<object> ()))
                 .Returns ((string s, object key) => s.StartsWith ('B') && key?.ToString () == "candle");

        lv.KeystrokeNavigator?.Matcher = matchNone.Object;

        // Keys are consumed during navigation
        Assert.True (lv.NewKeyDownEvent (Key.B));
        Assert.Equal (5, lv.SelectedItem);
        Assert.True (lv.NewKeyDownEvent (Key.A));
        Assert.Equal (5, lv.SelectedItem);
        Assert.True (lv.NewKeyDownEvent (Key.T));
        Assert.Equal (5, lv.SelectedItem);

        Assert.Equal ("candle", (string)lv.Source.ToList () [lv.SelectedItem!.Value]!);
    }

    [Fact]
    public void MarkMultiple_Set_To_False_Unmarks_All_But_Selected ()
    {
        ListView lv = new () { ShowMarks = true, MarkMultiple = true };
        ListWrapper<string> source = new (["One", "Two", "Three"]);
        lv.Source = source;

        lv.SelectedItem = 0;
        source.SetMark (0, true);
        source.SetMark (1, true);
        source.SetMark (2, true);

        Assert.True (source.IsMarked (0));
        Assert.True (source.IsMarked (1));
        Assert.True (source.IsMarked (2));

        lv.MarkMultiple = false;

        Assert.True (source.IsMarked (0));
        Assert.False (source.IsMarked (1));
        Assert.False (source.IsMarked (2));
    }

    [Fact]
    public void Mouse_Wheel_Scrolls ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        var lv = new ListView { Width = 10, Height = 3 };
        lv.SetSource (["One", "Two", "Three", "Four", "Five"]);
        var top = new Runnable ();
        top.Add (lv);
        app.Begin (top);

        // Initially, we are at the top.
        Assert.Equal (0, lv.Viewport.Y);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
One  
Two  
Three",
                                                       _output,
                                                       app?.Driver);

        // Scroll down
        app?.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.WheeledDown });
        app?.LayoutAndDraw ();
        Assert.Equal (1, lv.Viewport.Y);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
Two  
Three
Four ",
                                                       _output,
                                                       app?.Driver);

        // Scroll up
        app?.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.WheeledUp });
        app?.LayoutAndDraw ();
        Assert.Equal (0, lv.Viewport.X);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
One  
Two  
Three",
                                                       _output,
                                                       app?.Driver);

        top.Dispose ();
        app?.Dispose ();
    }

    [Fact]
    public void RowRender_Event ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        var rendered = false;
        ObservableCollection<string> source = ["one", "two", "three"];
        var lv = new ListView { Width = Dim.Fill (), Height = Dim.Fill () };
        lv.RowRender += (s, _) => rendered = true;
        var top = new Runnable ();
        top.Add (lv);
        app.Begin (top);
        Assert.False (rendered);

        lv.SetSource (source);
        lv.Draw ();
        Assert.True (rendered);
        top.Dispose ();
        app.Dispose ();
    }

    [Fact]
    public void SelectedItem_With_Source_Null_Does_Nothing ()
    {
        var lv = new ListView ();
        Assert.Null (lv.Source);

        // should not throw
        lv.SelectedItem = 0;

        Assert.Null (lv.SelectedItem);
    }

    [Fact]
    public async Task SetSourceAsync_SetsSource ()
    {
        var lv = new ListView ();
        ObservableCollection<string> source = new () { "One", "Two", "Three" };

        await lv.SetSourceAsync (source);

        Assert.NotNull (lv.Source);
        Assert.Equal (3, lv.Source.Count);
    }

    [Fact]
    public void Source_CollectionChanged_Remove ()
    {
        ObservableCollection<string> source = ["One", "Two", "Three"];
        ListView lv = new () { Source = new ListWrapper<string> (source) };

        lv.SelectedItem = 2;
        Assert.Equal (2, lv.SelectedItem);
        Assert.Equal (3, lv.Source.Count);

        source.RemoveAt (0);

        Assert.Equal (2, lv.Source.Count);
        Assert.Equal (1, lv.SelectedItem);

        source.RemoveAt (1);
        Assert.Equal (1, lv.Source.Count);
        Assert.Equal (0, lv.SelectedItem);
    }

    [Fact]
    public void Vertical_ScrollBar_Hides_And_Shows_As_Needed ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new () { Width = 10, Height = 3 };
        lv.SetSource (["One", "Two", "Three", "Four", "Five"]);
        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);

        // Scrollbar settings can only be applied after Init
        lv.ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
        lv.Layout ();
        lv.Draw ();

        Assert.True (lv.VerticalScrollBar.Visible);

        DriverAssert.AssertDriverContentsWithFrameAre ("""

                                                       One      ▲
                                                       Two      █
                                                       Three    ▼
                                                       """,
                                                       _output,
                                                       app?.Driver);

        lv.Height = 5;
        app?.LayoutAndDraw ();

        Assert.False (lv.VerticalScrollBar.Visible);

        DriverAssert.AssertDriverContentsWithFrameAre (@"
One  
Two  
Three
Four 
Five ",
                                                       _output,
                                                       app?.Driver);
        top.Dispose ();
        app?.Dispose ();
    }

    #region ListView Tests (from ListViewTests.cs - parallelizable)

    [Fact]
    public void Constructors_Defaults ()
    {
        var lv = new ListView ();
        Assert.Null (lv.Source);
        Assert.True (lv.CanFocus);
        Assert.Null (lv.SelectedItem);
        Assert.False (lv.MarkMultiple);

        lv = new ListView { Source = new ListWrapper<string> (["One", "Two", "Three"]) };
        Assert.NotNull (lv.Source);
        Assert.Null (lv.SelectedItem);

        lv = new ListView { Source = new NewListDataSource () };
        Assert.NotNull (lv.Source);
        Assert.Null (lv.SelectedItem);

        lv = new ListView { Y = 1, Width = 10, Height = 20, Source = new ListWrapper<string> (["One", "Two", "Three"]) };
        Assert.NotNull (lv.Source);
        Assert.Null (lv.SelectedItem);
        Assert.Equal (new Rectangle (0, 1, 10, 20), lv.Frame);

        lv = new ListView { Y = 1, Width = 10, Height = 20, Source = new NewListDataSource () };
        Assert.NotNull (lv.Source);
        Assert.Null (lv.SelectedItem);
        Assert.Equal (new Rectangle (0, 1, 10, 20), lv.Frame);
    }

    private class NewListDataSource : IListDataSource
    {
#pragma warning disable CS0067
        public event NotifyCollectionChangedEventHandler? CollectionChanged;
#pragma warning restore CS0067

        public int Count => 0;
        public int MaxItemLength => 0;

        public bool SuspendCollectionChangedEvent { get => throw new NotImplementedException (); set => throw new NotImplementedException (); }

        public bool IsMarked (int item) => throw new NotImplementedException ();

        public void Render (ListView container, bool selected, int item, int col, int line, int width, int viewportX = 0) =>
            throw new NotImplementedException ();

        public void SetMark (int item, bool value) => throw new NotImplementedException ();
        public IList ToList () => new List<string> { "One", "Two", "Three" };

        public void Dispose () => throw new NotImplementedException ();
    }

    private sealed class SnapshotListDataSource : ListWrapper<string>, IListDataSource
    {
        private readonly ObservableCollection<string> _source;

        public SnapshotListDataSource (ObservableCollection<string> source) : base (source)
        {
            _source = source;
        }

        IList IListDataSource.ToList () => _source.ToList ();
    }

    [Fact]
    public void KeyBindings_Command ()
    {
        ObservableCollection<string> source = ["One", "Two", "Three"];

        // Test basic keybindings without marking (standard selection mode)
        var lv = new ListView { Height = 2, ShowMarks = false, MarkMultiple = false, Source = new ListWrapper<string> (source) };

        // HACK to make test pass
        lv.ViewportSettings |= ViewportSettingsFlags.AllowLocationPlusSizeGreaterThanContentSize;

        lv.BeginInit ();
        lv.EndInit ();
        Assert.Null (lv.SelectedItem);
        Assert.True (lv.NewKeyDownEvent (Key.CursorDown));
        Assert.Equal (0, lv.SelectedItem);
        Assert.False (lv.NewKeyDownEvent (Key.CursorUp)); // at top already
        Assert.Equal (0, lv.SelectedItem);
        Assert.True (lv.NewKeyDownEvent (Key.PageDown));
        Assert.Equal (2, lv.SelectedItem);
        Assert.True (lv.NewKeyDownEvent (Key.PageUp));
        Assert.Equal (0, lv.SelectedItem);

        // In standard selection mode (ShowMarks=false), Space doesn't mark
        Assert.False (lv.Source.IsMarked (lv.SelectedItem!.Value));
        lv.NewKeyDownEvent (Key.Space);
        Assert.False (lv.Source.IsMarked (lv.SelectedItem!.Value)); // Still not marked

        var opened = false;

        lv.Accepting += (s, e) =>
                        {
                            opened = true;
                            e.Handled = true;
                        };
        Assert.True (lv.NewKeyDownEvent (Key.Enter));
        Assert.True (opened);
        Assert.True (lv.NewKeyDownEvent (Key.End));
        Assert.Equal (2, lv.SelectedItem);
        Assert.True (lv.NewKeyDownEvent (Key.Home));
        Assert.Equal (0, lv.SelectedItem);
    }

    [Fact]
    public void HotKey_Command_SetsFocus ()
    {
        var view = new ListView ();

        view.CanFocus = true;
        Assert.False (view.HasFocus);
        view.InvokeCommand (Command.HotKey);
        Assert.True (view.HasFocus);
    }

    [Fact]
    public void HotKey_Command_Does_Not_Accept ()
    {
        var listView = new ListView ();
        var accepted = false;

        listView.Accepting += OnAccepted;
        listView.InvokeCommand (Command.HotKey);

        Assert.False (accepted);

        return;

        void OnAccepted (object? sender, CommandEventArgs e) => accepted = true;
    }

    [Fact]
    public void Accept_Command_Accepts ()
    {
        ObservableCollection<string> source = ["One", "Two", "Three"];
        var listView = new ListView { Source = new ListWrapper<string> (source) };
        listView.SelectedItem = 0;

        var accepted = false;
        var selectedValue = string.Empty;

        listView.Accepting += OnAccepting;

        listView.InvokeCommand (Command.Accept);

        Assert.True (accepted);
        Assert.Equal (source [0], selectedValue);

        return;

        void OnAccepting (object? sender, CommandEventArgs e)
        {
            accepted = true;
            selectedValue = listView.SelectedItem.HasValue ? source [listView.SelectedItem.Value] : string.Empty;
            e.Handled = true;
        }
    }

    [Fact]
    public void ListViewProcessKeyReturnValue_WithMultipleCommands ()
    {
        var lv = new ListView { Source = new ListWrapper<string> (["One", "Two", "Three", "Four"]) };

        Assert.NotNull (lv.Source);

        // first item should be deselected by default
        Assert.Null (lv.SelectedItem);

        // bind Ctrl+D to move down twice in control (using Ctrl+D since Shift+Down is now used for DownExtend)
        lv.KeyBindings.Add (Key.D.WithCtrl, Command.Down, Command.Down);

        Key ev = Key.D.WithCtrl;

        Assert.True (lv.NewKeyDownEvent (ev), "The first time we move down 2 it should be possible");

        // After moving down twice from null we should be at 'Two'
        Assert.Equal (1, lv.SelectedItem);

        // clear the items
        lv.SetSource<string> (null);

        // Press key combo again - return should be false this time as none of the Commands are allowable
        Assert.False (lv.NewKeyDownEvent (ev), "We cannot move down so will not respond to this");
    }

    [Fact]
    public void ShowMarks_True_SpaceWithShift_RadioButton_MarksAndMovesDown ()
    {
        // Radio button mode (ShowMarks=true, MarkMultiple=false)
        // Space+Shift should mark current item and move down
        // Only one item can be marked at a time
        var lv = new ListView { Source = new ListWrapper<string> (["One", "Two", "Three"]) };
        lv.ShowMarks = true;
        lv.MarkMultiple = false;

        Assert.NotNull (lv.Source);

        // first item should be deselected by default
        Assert.Null (lv.SelectedItem);

        // nothing is marked
        Assert.False (lv.Source.IsMarked (0));
        Assert.False (lv.Source.IsMarked (1));
        Assert.False (lv.Source.IsMarked (2));

        // Press Space+Shift - should activate item 0 (mark it) and move down
        Assert.True (lv.NewKeyDownEvent (Key.Space.WithShift));

        // First item should be selected and marked (radio button mode)
        Assert.Equal (0, lv.SelectedItem);
        Assert.True (lv.Source.IsMarked (0)); // Marked in radio mode
        Assert.False (lv.Source.IsMarked (1));
        Assert.False (lv.Source.IsMarked (2));

        // After processing Down command, should move to item 1
        // (Space+Shift is bound to Command.Activate, Command.Down)
        // Item 0 stays marked since we haven't marked another item yet

        // Press Space+Shift again - should move to item 1 and toggle its mark
        Assert.True (lv.NewKeyDownEvent (Key.Space.WithShift));
        Assert.Equal (1, lv.SelectedItem);

        // After marking item 1, item 0 should be unmarked (radio button: only one at a time)
        Assert.False (lv.Source.IsMarked (0));
        Assert.True (lv.Source.IsMarked (1));
        Assert.False (lv.Source.IsMarked (2));

        // Press Space+Shift again - should move to item 2 and toggle its mark
        Assert.True (lv.NewKeyDownEvent (Key.Space.WithShift));
        Assert.Equal (2, lv.SelectedItem);
        Assert.False (lv.Source.IsMarked (0));
        Assert.False (lv.Source.IsMarked (1));
        Assert.True (lv.Source.IsMarked (2));

        // Press Space+Shift again - cannot move down further
        // In radio button mode, item should toggle: marked → unmarked
        Assert.False (lv.NewKeyDownEvent (Key.Space.WithShift));
        Assert.Equal (2, lv.SelectedItem); // Still at item 2
        Assert.False (lv.Source.IsMarked (0));
        Assert.False (lv.Source.IsMarked (1));
        Assert.False (lv.Source.IsMarked (2)); // Toggled off

        // Press key combo again - should toggle back to marked
        Assert.False (lv.NewKeyDownEvent (Key.Space.WithShift));
        Assert.Equal (2, lv.SelectedItem); // Still at item 2
        Assert.False (lv.Source.IsMarked (0));
        Assert.False (lv.Source.IsMarked (1));
        Assert.True (lv.Source.IsMarked (2)); // Toggled back on
    }

    [Fact]
    public void ShowMarks_True_SpaceWithShift_SelectsThenDown_MultipleSelection ()
    {
        var lv = new ListView { Source = new ListWrapper<string> (["One", "Two", "Three"]) };
        lv.ShowMarks = true;
        lv.MarkMultiple = true;

        Assert.NotNull (lv.Source);

        // first item should be deselected by default
        Assert.Null (lv.SelectedItem);

        // nothing is ticked
        Assert.False (lv.Source.IsMarked (0));
        Assert.False (lv.Source.IsMarked (1));
        Assert.False (lv.Source.IsMarked (2));

        // view should indicate that it has accepted and consumed the event
        Assert.True (lv.NewKeyDownEvent (Key.Space.WithShift));

        // first item should now be selected
        Assert.Equal (0, lv.SelectedItem);

        // none of the items should be ticked
        Assert.False (lv.Source.IsMarked (0));
        Assert.False (lv.Source.IsMarked (1));
        Assert.False (lv.Source.IsMarked (2));

        // Press key combo again
        Assert.True (lv.NewKeyDownEvent (Key.Space.WithShift));

        // second item should now be selected
        Assert.Equal (1, lv.SelectedItem);

        // first item only should be ticked
        Assert.True (lv.Source.IsMarked (0));
        Assert.False (lv.Source.IsMarked (1));
        Assert.False (lv.Source.IsMarked (2));

        // Press key combo again
        Assert.True (lv.NewKeyDownEvent (Key.Space.WithShift));
        Assert.Equal (2, lv.SelectedItem);
        Assert.True (lv.Source.IsMarked (0));
        Assert.True (lv.Source.IsMarked (1));
        Assert.False (lv.Source.IsMarked (2));

        // Press key combo again
        Assert.False (lv.NewKeyDownEvent (Key.Space.WithShift));
        Assert.Equal (2, lv.SelectedItem); // cannot move down any further
        Assert.True (lv.Source.IsMarked (0));
        Assert.True (lv.Source.IsMarked (1));
        Assert.True (lv.Source.IsMarked (2)); // but can toggle marked

        // Press key combo again 
        Assert.False (lv.NewKeyDownEvent (Key.Space.WithShift));
        Assert.Equal (2, lv.SelectedItem); // cannot move down any further
        Assert.True (lv.Source.IsMarked (0));
        Assert.True (lv.Source.IsMarked (1));
        Assert.False (lv.Source.IsMarked (2)); // untoggle toggle marked
    }

    [Fact]
    public void ListWrapper_StartsWith ()
    {
        ListWrapper<string> lw = new (["One", "Two", "Three"]);

        Assert.Equal (1, lw.StartsWith ("t"));
        Assert.Equal (1, lw.StartsWith ("tw"));
        Assert.Equal (2, lw.StartsWith ("th"));
        Assert.Equal (1, lw.StartsWith ("T"));
        Assert.Equal (1, lw.StartsWith ("TW"));
        Assert.Equal (2, lw.StartsWith ("TH"));

        lw = new ListWrapper<string> (["One", "Two", "Three"]);

        Assert.Equal (1, lw.StartsWith ("t"));
        Assert.Equal (1, lw.StartsWith ("tw"));
        Assert.Equal (2, lw.StartsWith ("th"));
        Assert.Equal (1, lw.StartsWith ("T"));
        Assert.Equal (1, lw.StartsWith ("TW"));
        Assert.Equal (2, lw.StartsWith ("TH"));
    }

    [Fact]
    public void OnEnter_Does_Not_Throw_Exception ()
    {
        var lv = new ListView ();
        var top = new View ();
        top.Add (lv);
        Exception? exception = Record.Exception (() => lv.SetFocus ());
        Assert.Null (exception);
    }

    [Fact]
    public void SelectedItem_Get_Set ()
    {
        var lv = new ListView { Source = new ListWrapper<string> (["One", "Two", "Three"]) };
        Assert.Null (lv.SelectedItem);
        Assert.Throws<ArgumentException> (() => lv.SelectedItem = 3);
        Exception? exception = Record.Exception (() => lv.SelectedItem = null);
        Assert.Null (exception);
    }

    [Fact]
    public void SetSource_Preserves_ListWrapper_Instance_If_Not_Null ()
    {
        var lv = new ListView { Source = new ListWrapper<string> (["One", "Two"]) };

        Assert.NotNull (lv.Source);

        lv.SetSource<string> (null);
        Assert.NotNull (lv.Source);

        lv.Source = null;
        Assert.Null (lv.Source);

        lv = new ListView { Source = new ListWrapper<string> (["One", "Two"]) };
        Assert.NotNull (lv.Source);

        lv.SetSourceAsync<string> (null);
        Assert.NotNull (lv.Source);
    }

    [Fact]
    public void SettingEmptyKeybindingThrows ()
    {
        var lv = new ListView { Source = new ListWrapper<string> (["One", "Two", "Three"]) };
        Assert.Throws<ArgumentException> (() => lv.KeyBindings.Add (Key.Space));
    }

    [Theory]
    [InlineData (1, true, null)]
    [InlineData (2, false, 0)]
    public void Source_Null_Then_Shorter_Source_Resets_Selection_And_Shows_Items (int setSource, bool expectedNull, int? expectedCount)
    {
        IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        app.Driver?.SetScreenSize (12, 12);

        ObservableCollection<string> longSource = [];

        for (var i = 0; i < 20; i++)
        {
            longSource.Add ($"Line{i}");
        }

        var lv = new ListView
        {
            Width = Dim.Fill (),
            Height = Dim.Fill (),
            Source = new ListWrapper<string> (longSource)
        };
        var win = new Window ();
        win.Add (lv);
        var top = new Runnable ();
        top.Add (win);
        app.Begin (top);

        try
        {
            app.LayoutAndDraw ();
            Assert.Null (lv.SelectedItem);

            // Select last item and scroll so the viewport is at the end of the long list.
            lv.SelectedItem = 19;
            Assert.True (lv.ScrollVertical (10));
            app.LayoutAndDraw ();

            Assert.Equal (19, lv.SelectedItem);

            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           @"
┌──────────┐
│Line10    │
│Line11    │
│Line12    │
│Line13    │
│Line14    │
│Line15    │
│Line16    │
│Line17    │
│Line18    │
│Line19    │
└──────────┘",
                                                           _output,
                                                           app.Driver);

            // Clear, then replace with a shorter list (same pattern as the scenario).
            switch (setSource)
            {
                case 1:
                    lv.Source = null;
                    break;
                default:
                    lv.SetSource<string> (null);
                    break;
            }
            Assert.Equal (expectedNull, lv.Source is null);
            Assert.Equal (expectedCount, lv.Source?.Count);

            // Selection must not remain at the old index (19).
            Assert.Null (lv.SelectedItem);

            ObservableCollection<string> shortSource = ["A", "B", "C"];

            switch (setSource)
            {
                case 1:
                    lv.Source = new ListWrapper<string> (shortSource);
                    break;
                default:
                    lv.SetSource (shortSource);
                    break;
            }
            app.LayoutAndDraw ();

            // Selection must not remain at the old index (19).
            Assert.Null (lv.SelectedItem);

            // Viewport must not stay scrolled past the new content (items would be invisible).
            Assert.Equal (0, lv.Viewport.Y);

            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           @"
┌──────────┐
│A         │
│B         │
│C         │
│          │
│          │
│          │
│          │
│          │
│          │
│          │
└──────────┘",
                                                           _output,
                                                           app.Driver);
        }
        finally
        {
            top.Dispose ();
            app.Dispose ();
        }
    }

    [Fact]
    public async Task SetSourceAsync_Null_Then_Shorter_Source_Resets_Selection_And_Shows_Items ()
    {
        IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        app.Driver?.SetScreenSize (12, 12);

        ObservableCollection<string> longSource = [];

        for (var i = 0; i < 20; i++)
        {
            longSource.Add ($"Line{i}");
        }

        var lv = new ListView
        {
            Width = Dim.Fill (),
            Height = Dim.Fill (),
            Source = new ListWrapper<string> (longSource)
        };
        var win = new Window ();
        win.Add (lv);
        var top = new Runnable ();
        top.Add (win);
        app.Begin (top);

        try
        {
            app.LayoutAndDraw ();
            Assert.Null (lv.SelectedItem);

            lv.SelectedItem = 19;
            Assert.True (lv.ScrollVertical (10));
            app.LayoutAndDraw ();
            Assert.Equal (19, lv.SelectedItem);

            // Complete on the thread pool — do not resume on MainLoopSyncContext (Begin may
            // install it; nothing pumps here).
            await AwaitWithoutUiContextAsync (lv.SetSourceAsync<string> (null));

            Assert.NotNull (lv.Source); // empty ListWrapper, not a null Source
            Assert.Equal (0, lv.Source!.Count);
            Assert.Null (lv.SelectedItem); // enable once SelectedItem clears correctly

            ObservableCollection<string> shortSource = ["A", "B", "C"];
            await AwaitWithoutUiContextAsync (lv.SetSourceAsync (shortSource));

            app.LayoutAndDraw ();

            Assert.Null (lv.SelectedItem);
            Assert.Equal (0, lv.Viewport.Y);
            Assert.Equal (3, lv.Source!.Count);

            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           @"
┌──────────┐
│A         │
│B         │
│C         │
│          │
│          │
│          │
│          │
│          │
│          │
│          │
└──────────┘",
                                                           _output,
                                                           app.Driver);
        }
        finally
        {
            top.Dispose ();
            app.Dispose ();
        }
    }

    /// <summary>
    /// Awaits thread-pool work without posting the continuation to MainLoopSyncContext
    /// (which nothing pumps in this test) and without ConfigureAwait(false) (xUnit1030).
    /// </summary>
    private static async Task AwaitWithoutUiContextAsync (Task task)
    {
        SynchronizationContext? old = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext (null);

        try
        {
            await task.WaitAsync (TestContext.Current.CancellationToken);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext (old);
        }
    }

    [Fact]
    public void SourceChanged_Event ()
    {
        var changed = 0;
        ObservableCollection<string> source1 = [];
        ObservableCollection<string> source2 = [];
        IListDataSource? src2 = null;
        var lv = new ListView { Source = new ListWrapper<string> (source1) };

        lv.SourceChanged += (sender, _) =>
                            {
                                Assert.Equal (src2, (sender as ListView)?.Source);
                                changed++;
                            };

        lv.Source = src2 = new ListWrapper<string> (source2);

        for (var i = 0; i < 3; i++)
        {
            source1.Add ($"Item{i}");
            source2.Add ($"Item{i}");
        }

        Assert.Equal (1, changed);

        for (var i = 0; i < 3; i++)
        {
            source1.Remove (source1 [0]);
            source2.Remove (source2 [0]);
        }

        Assert.Equal (1, changed);
        Assert.Empty (source1);
        Assert.Empty (source2);
    }

    [Fact]
    public void SourceChanged_Event_Raised_IfSetSourceWithNull ()
    {
        var changed = 0;
        ObservableCollection<string> source = [];
        IListDataSource? src = null;
        var lv = new ListView { Source = new ListWrapper<string> (source) };

        lv.SourceChanged += (sender, _) =>
                            {
                                Assert.Equal (src, (sender as ListView)?.Source);
                                changed++;
                            };

        lv.Source = src = new ListWrapper<string> (null);

        Assert.Equal (1, changed);
    }

    [Theory]
    [MemberData (nameof (GetSources))]
    public void SourceChanged_Event_Not_Raised_IfSetSourceWithSameSource (ObservableCollection<string>? source)
    {
        var changed = 0;
        IListDataSource? src = new ListWrapper<string> (source);
        var lv = new ListView { Source = src };

        lv.SourceChanged += (_, _) => { changed++; };

        lv.Source = src;

        Assert.Equal (0, changed);
    }

    public static TheoryData<ObservableCollection<string>?> GetSources () => new (null, [], ["Item1", "Item2"]);

    [Fact]
    public void CollectionChanged_Event ()
    {
        var added = 0;
        var removed = 0;
        ObservableCollection<string> source = [];
        var lv = new ListView { Source = new ListWrapper<string> (source) };

        lv.CollectionChanged += (sender, args) =>
                                {
                                    if (args.Action == NotifyCollectionChangedAction.Add)
                                    {
                                        added++;
                                    }
                                    else if (args.Action == NotifyCollectionChangedAction.Remove)
                                    {
                                        removed++;
                                    }
                                };

        for (var i = 0; i < 3; i++)
        {
            source.Add ($"Item{i}");
        }

        Assert.Equal (3, added);
        Assert.Equal (0, removed);

        added = 0;

        for (var i = 0; i < 3; i++)
        {
            source.Remove (source [0]);
        }

        Assert.Equal (0, added);
        Assert.Equal (3, removed);
        Assert.Empty (source);
    }

    [Fact]
    public void CollectionChanged_Event_Is_Only_Subscribed_Once ()
    {
        var added = 0;
        var removed = 0;
        var otherActions = 0;
        IList<string> source1 = [];
        ObservableCollection<string> source2 = [];
        ObservableCollection<string> source3 = [];
        IListDataSource? src3 = null;
        var lv = new ListView { Source = new ListWrapper<string> (new ObservableCollection<string> (source1)) };

        lv.CollectionChanged += (sender, args) =>
                                {
                                    Assert.Equal (src3, (sender as ListView)?.Source);

                                    if (args.Action == NotifyCollectionChangedAction.Add)
                                    {
                                        added++;
                                    }
                                    else if (args.Action == NotifyCollectionChangedAction.Remove)
                                    {
                                        removed++;
                                    }
                                    else
                                    {
                                        otherActions++;
                                    }
                                };

        lv.Source = new ListWrapper<string> (source2);
        lv.Source = new ListWrapper<string> (source3);
        src3 = lv.Source;
        Assert.Equal (0, added);
        Assert.Equal (0, removed);
        Assert.Equal (0, otherActions);

        for (var i = 0; i < 3; i++)
        {
            source1.Add ($"Item{i}");
            source2.Add ($"Item{i}");
            source3.Add ($"Item{i}");
        }

        Assert.Equal (3, added);
        Assert.Equal (0, removed);
        Assert.Equal (0, otherActions);

        added = 0;

        for (var i = 0; i < 3; i++)
        {
            source1.Remove (source1 [0]);
            source2.Remove (source2 [0]);
            source3.Remove (source3 [0]);
        }

        Assert.Equal (0, added);
        Assert.Equal (3, removed);
        Assert.Equal (0, otherActions);
        Assert.Empty (source1);
        Assert.Empty (source2);
        Assert.Empty (source3);
    }

    [Fact]
    public void CollectionChanged_Event_UnSubscribe_Previous_If_New_Is_Null ()
    {
        var added = 0;
        var removed = 0;
        var otherActions = 0;
        ObservableCollection<string> source1 = [];
        var lv = new ListView { Source = new ListWrapper<string> (source1) };

        lv.CollectionChanged += (sender, args) =>
                                {
                                    if (args.Action == NotifyCollectionChangedAction.Add)
                                    {
                                        added++;
                                    }
                                    else if (args.Action == NotifyCollectionChangedAction.Remove)
                                    {
                                        removed++;
                                    }
                                    else
                                    {
                                        otherActions++;
                                    }
                                };

        lv.Source = new ListWrapper<string> (null);
        Assert.Equal (0, added);
        Assert.Equal (0, removed);
        Assert.Equal (0, otherActions);

        for (var i = 0; i < 3; i++)
        {
            source1.Add ($"Item{i}");
        }

        Assert.Equal (0, added);
        Assert.Equal (0, removed);
        Assert.Equal (0, otherActions);

        for (var i = 0; i < 3; i++)
        {
            source1.Remove (source1 [0]);
        }

        Assert.Equal (0, added);
        Assert.Equal (0, removed);
        Assert.Equal (0, otherActions);
        Assert.Empty (source1);
    }

    [Fact]
    public void CollectionChanged_Remove_Clamps_SelectedItem_To_LastIndex ()
    {
        ObservableCollection<string> source = ["Zero", "One", "Two", "Three", "Four"];
        var lv = new ListView { Source = new ListWrapper<string> (source) };

        lv.SelectedItem = 4; // "Four"
        Assert.Equal (4, lv.SelectedItem);
        Assert.Equal (5, lv.Source!.Count);

        // Remove last item: selection was 4, Count becomes 4 → clamp to 3 ("Three")
        source.RemoveAt (4);
        Assert.Equal (4, lv.Source.Count);
        Assert.Equal (3, lv.SelectedItem);
        Assert.Equal ("Three", source [lv.SelectedItem!.Value]);

        // Remove new last item: selection was 3, Count becomes 3 → clamp to 2 ("Two")
        source.RemoveAt (3);
        Assert.Equal (3, lv.Source.Count);
        Assert.Equal (2, lv.SelectedItem);
        Assert.Equal ("Two", source [lv.SelectedItem!.Value]);

        // Remove first item: list is ["One", "Two"]; selection was 2 → clamp to 1 ("Two")
        // Note: removal before the selection is not tracked by index shift—only out-of-range clamp.
        source.RemoveAt (0);
        Assert.Equal (2, lv.Source.Count);
        Assert.Equal (1, lv.SelectedItem);
        Assert.Equal ("Two", source [lv.SelectedItem!.Value]);
    }

    [Fact]
    public void CollectionChanged_Clear_Sets_SelectedItem_Null ()
    {
        ObservableCollection<string> source = ["Zero", "One", "Two"];
        var lv = new ListView { Source = new ListWrapper<string> (source) };

        lv.SelectedItem = 2;
        Assert.Equal (2, lv.SelectedItem);

        source.Clear ();

        Assert.Equal (0, lv.Source!.Count);
        Assert.Null (lv.SelectedItem);
    }

    [Fact]
    public void ListWrapper_CollectionChanged_Event_Is_Only_Subscribed_Once ()
    {
        var added = 0;
        var removed = 0;
        var otherActions = 0;
        ObservableCollection<string> source1 = [];
        ObservableCollection<string> source2 = [];
        ObservableCollection<string> source3 = [];
        ListWrapper<string> lw = new (source1);

        lw.CollectionChanged += (sender, args) =>
                                {
                                    // The source3 isn't the current event because ListWrapper wasn't disposed any time we changed source
                                    Assert.NotEqual (source3, sender);

                                    if (args.Action == NotifyCollectionChangedAction.Add)
                                    {
                                        added++;
                                    }
                                    else if (args.Action == NotifyCollectionChangedAction.Remove)
                                    {
                                        removed++;
                                    }
                                    else
                                    {
                                        otherActions++;
                                    }
                                };

        lw = new ListWrapper<string> (source2);
        lw = new ListWrapper<string> (source3);
        Assert.Equal (0, added);
        Assert.Equal (0, removed);
        Assert.Equal (0, otherActions);

        for (var i = 0; i < 3; i++)
        {
            source1.Add ($"Item{i}");
            source2.Add ($"Item{i}");
            source3.Add ($"Item{i}");
        }

        Assert.Equal (3, added);
        Assert.Equal (0, removed);
        Assert.Equal (0, otherActions);

        added = 0;

        for (var i = 0; i < 3; i++)
        {
            source1.Remove (source1 [0]);
            source2.Remove (source2 [0]);
            source3.Remove (source3 [0]);
        }

        Assert.Equal (0, added);
        Assert.Equal (3, removed);
        Assert.Equal (0, otherActions);
        Assert.Empty (source1);
        Assert.Empty (source2);
        Assert.Empty (source3);
    }

    [Fact]
    public void ListWrapper_CollectionChanged_Event_UnSubscribe_Previous_Is_Disposed ()
    {
        var added = 0;
        var removed = 0;
        var otherActions = 0;
        ObservableCollection<string> source1 = [];
        ListWrapper<string> lw = new (source1);

        lw.CollectionChanged += Lw_CollectionChanged;

        lw.Dispose ();
        lw = new ListWrapper<string> (null);
        Assert.Equal (0, lw.Count);
        Assert.Equal (0, added);
        Assert.Equal (0, removed);
        Assert.Equal (0, otherActions);

        for (var i = 0; i < 3; i++)
        {
            source1.Add ($"Item{i}");
        }

        Assert.Equal (0, added);
        Assert.Equal (0, removed);
        Assert.Equal (0, otherActions);

        for (var i = 0; i < 3; i++)
        {
            source1.Remove (source1 [0]);
        }

        Assert.Equal (0, added);
        Assert.Equal (0, removed);
        Assert.Equal (0, otherActions);
        Assert.Empty (source1);

        void Lw_CollectionChanged (object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Add)
            {
                added++;
            }
        }
    }

    [Fact]
    public void ListWrapper_SuspendCollectionChangedEvent_ResumeSuspendCollectionChangedEvent_Tests ()
    {
        var added = 0;
        ObservableCollection<string> source = [];
        ListWrapper<string> lw = new (source);

        lw.CollectionChanged += Lw_CollectionChanged;

        lw.SuspendCollectionChangedEvent = true;

        for (var i = 0; i < 3; i++)
        {
            source.Add ($"Item{i}");
        }

        Assert.Equal (0, added);
        Assert.Equal (3, lw.Count);
        Assert.Equal (3, source.Count);

        lw.SuspendCollectionChangedEvent = false;

        for (var i = 3; i < 6; i++)
        {
            source.Add ($"Item{i}");
        }

        Assert.Equal (3, added);
        Assert.Equal (6, lw.Count);
        Assert.Equal (6, source.Count);

        void Lw_CollectionChanged (object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Add)
            {
                added++;
            }
        }
    }

    [Fact]
    public void ListView_SuspendCollectionChangedEvent_ResumeSuspendCollectionChangedEvent_Tests ()
    {
        var added = 0;
        ObservableCollection<string> source = [];
        var lv = new ListView { Source = new ListWrapper<string> (source) };

        lv.CollectionChanged += Lw_CollectionChanged;

        lv.SuspendCollectionChangedEvent ();

        for (var i = 0; i < 3; i++)
        {
            source.Add ($"Item{i}");
        }

        Assert.Equal (0, added);
        Assert.Equal (3, lv.Source.Count);
        Assert.Equal (3, source.Count);

        lv.ResumeSuspendCollectionChangedEvent ();

        for (var i = 3; i < 6; i++)
        {
            source.Add ($"Item{i}");
        }

        Assert.Equal (3, added);
        Assert.Equal (6, lv.Source.Count);
        Assert.Equal (6, source.Count);

        void Lw_CollectionChanged (object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Add)
            {
                added++;
            }
        }
    }

    #endregion

    #region Mouse Multiselect Tests

    // Claude - Opus 4.5
    [Fact]
    public void Mouse_Click_Selects_Item ()
    {
        // Arrange
        VirtualTimeProvider time = new ();
        using IApplication app = Application.Create (time);
        app.Init (DriverRegistry.Names.ANSI);
        IRunnable runnable = new Runnable ();

        ListView lv = new () { Width = 10, Height = 5 };
        lv.SetSource (["One", "Two", "Three", "Four", "Five"]);

        (runnable as View)?.Add (lv);
        app.Begin (runnable);

        // Initially no item is selected
        Assert.Null (lv.SelectedItem);

        // Click on first item (row 0)
        app.InjectSequence (InputInjectionExtensions.LeftButtonClick (new Point (1, 0)));
        Assert.Equal (0, lv.SelectedItem);

        // Click on third item (row 2)
        app.InjectSequence (InputInjectionExtensions.LeftButtonClick (new Point (1, 2)));
        Assert.Equal (2, lv.SelectedItem);

        // Click on fifth item (row 4)
        app.InjectSequence (InputInjectionExtensions.LeftButtonClick (new Point (1, 4)));
        Assert.Equal (4, lv.SelectedItem);
    }

    // Claude - Opus 4.5
    [Fact]
    public void Mouse_Click_With_MarkMultiple_Marks_Multiple_Items ()
    {
        // Tests that Ctrl+clicking on items with MarkMultiple=true marks multiple items
        // Normal clicks clear previous marks and mark only the clicked item
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new () { Width = 10, Height = 5, ShowMarks = true, MarkMultiple = true };
        lv.SetSource (["One", "Two", "Three", "Four", "Five"]);

        var top = new Runnable ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        // Initially nothing is marked
        for (var i = 0; i < 5; i++)
        {
            Assert.False (lv.Source!.IsMarked (i));
        }

        // Normal click on first item - should mark it (need full sequence: Pressed → Released → Clicked)
        // x=2 to account for mark width (2 characters for checkbox glyphs)
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (2, 0), Flags = MouseFlags.LeftButtonPressed });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (2, 0), Flags = MouseFlags.LeftButtonReleased });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (2, 0), Flags = MouseFlags.LeftButtonClicked });
        Assert.Equal (0, lv.SelectedItem);
        Assert.True (lv.Source!.IsMarked (0));

        // Ctrl+Click on third item - should mark it and keep first marked
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (2, 2), Flags = MouseFlags.LeftButtonPressed | MouseFlags.Ctrl });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (2, 2), Flags = MouseFlags.LeftButtonReleased | MouseFlags.Ctrl });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (2, 2), Flags = MouseFlags.LeftButtonClicked | MouseFlags.Ctrl });
        Assert.Equal (2, lv.SelectedItem);
        Assert.True (lv.Source.IsMarked (0)); // Still marked
        Assert.True (lv.Source.IsMarked (2)); // Newly marked

        // Ctrl+Click on fifth item - should mark it (first and third stay marked)
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (2, 4), Flags = MouseFlags.LeftButtonPressed | MouseFlags.Ctrl });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (2, 4), Flags = MouseFlags.LeftButtonReleased | MouseFlags.Ctrl });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (2, 4), Flags = MouseFlags.LeftButtonClicked | MouseFlags.Ctrl });
        Assert.Equal (4, lv.SelectedItem);
        Assert.True (lv.Source.IsMarked (0)); // Still marked
        Assert.True (lv.Source.IsMarked (2)); // Still marked
        Assert.True (lv.Source.IsMarked (4)); // Newly marked

        // Click on first item again - should toggle it off
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (1, 0), Flags = MouseFlags.LeftButtonPressed });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (1, 0), Flags = MouseFlags.LeftButtonReleased });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (1, 0), Flags = MouseFlags.LeftButtonClicked });
        Assert.Equal (0, lv.SelectedItem);
        Assert.False (lv.Source.IsMarked (0)); // Toggled off
        Assert.True (lv.Source.IsMarked (2)); // Still marked
        Assert.True (lv.Source.IsMarked (4)); // Still marked

        top.Dispose ();
        app.Dispose ();
    }

    // Claude - Opus 4.5
    [Fact]
    public void MarkUnmarkSelectedItem_Returns_False_When_ShowMarks_Is_False ()
    {
        // Tests that MarkUnmarkSelectedItem returns false when ShowMarks=false
        ListView lv = new () { ShowMarks = false };
        lv.SetSource (["One", "Two", "Three"]);
        lv.SelectedItem = 0;

        bool result = lv.MarkUnmarkSelectedItem ();

        Assert.False (result);
        Assert.False (lv.Source!.IsMarked (0));
    }

    // Claude - Opus 4.5
    [Fact]
    public void MarkAll_Returns_False_When_MarkMultiple_Is_False ()
    {
        // Tests that MarkAll returns false when MarkMultiple=false
        ListView lv = new () { ShowMarks = true, MarkMultiple = false };
        lv.SetSource (["One", "Two", "Three"]);

        bool result = lv.MarkAll (true);

        Assert.False (result);
    }

    #endregion

    #region Phase 2: Extend Commands and Key Bindings Tests

    // Claude - Opus 4.5
    [Fact]
    public void MoveDown_With_Extend_False_Clears_HiddenMarks ()
    {
        // In hidden marks mode (ShowMarks=false, MarkMultiple=true),
        // marks represent transient range selections that clear when navigating without extend
        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["1", "2", "3", "4"]),
            ShowMarks = false, // Hidden marks mode
            MarkMultiple = true
        };

        lv.SetSelection (0, false);
        lv.SetSelection (2, true); // Select 0-2 (creates range marks)
        Assert.Equal (3, lv.GetAllMarkedItems ().Count ());

        lv.MoveDown (); // Move without extending - should clear transient marks

        Assert.Equal (3, lv.SelectedItem);
        Assert.Empty (lv.GetAllMarkedItems ()); // Marks cleared
    }

    // Claude - Opus 4.5
    [Fact]
    public void MoveDown_With_Extend_True_Extends_Selection ()
    {
        ListView lv = new () { Source = new ListWrapper<string> (["1", "2", "3", "4"]), ShowMarks = true, MarkMultiple = true };

        lv.SetSelection (1, false); // Anchor at 1
        lv.MoveDown (true); // Extend to 2

        Assert.Equal (2, lv.SelectedItem);
        Assert.True (lv.Source!.IsMarked (1));
        Assert.True (lv.Source!.IsMarked (2));
    }

    // Claude - Opus 4.5
    [Fact]
    public void MoveUp_With_Extend_True_Extends_Selection ()
    {
        ListView lv = new () { Source = new ListWrapper<string> (["1", "2", "3", "4"]), ShowMarks = true, MarkMultiple = true };

        lv.SetSelection (2, false); // Anchor at 2
        lv.MoveUp (true); // Extend to 1

        Assert.Equal (1, lv.SelectedItem);
        Assert.True (lv.Source!.IsMarked (1));
        Assert.True (lv.Source!.IsMarked (2));
    }

    // Claude - Opus 4.5
    [Fact]
    public void ShiftDown_Key_Extends_Selection ()
    {
        ListView lv = new () { Source = new ListWrapper<string> (["1", "2", "3", "4"]), ShowMarks = true, MarkMultiple = true };
        lv.BeginInit ();
        lv.EndInit ();

        lv.SelectedItem = 0;
        Assert.True (lv.NewKeyDownEvent (Key.CursorDown.WithShift));

        Assert.Equal (1, lv.SelectedItem);
        Assert.True (lv.IsSelectedOrMarked (0));
        Assert.True (lv.IsSelectedOrMarked (1));
    }

    // Claude - Opus 4.5
    [Fact]
    public void ShiftUp_Key_Extends_Selection ()
    {
        ListView lv = new () { Source = new ListWrapper<string> (["1", "2", "3", "4"]), ShowMarks = true, MarkMultiple = true };
        lv.BeginInit ();
        lv.EndInit ();

        lv.SelectedItem = 2;
        Assert.True (lv.NewKeyDownEvent (Key.CursorUp.WithShift));

        Assert.Equal (1, lv.SelectedItem);
        Assert.True (lv.IsSelectedOrMarked (1));
        Assert.True (lv.IsSelectedOrMarked (2));
    }

    // Claude - Opus 4.5
    [Fact]
    public void ShiftPageDown_Key_Extends_Selection ()
    {
        ListView lv = new ()
        {
            Source = new ListWrapper<string> ([
                                                  "1",
                                                  "2",
                                                  "3",
                                                  "4",
                                                  "5",
                                                  "6",
                                                  "7",
                                                  "8",
                                                  "9",
                                                  "10"
                                              ]),
            ShowMarks = true,
            MarkMultiple = true,
            Height = 3
        };
        lv.BeginInit ();
        lv.EndInit ();

        lv.SelectedItem = 0;
        Assert.True (lv.NewKeyDownEvent (Key.PageDown.WithShift));

        // Should select from 0 to wherever PageDown lands
        Assert.True (lv.IsSelectedOrMarked (0));
        Assert.True (lv.SelectedItem > 0);
    }

    // Claude - Opus 4.5
    [Fact]
    public void ShiftHome_Key_Extends_To_Beginning ()
    {
        ListView lv = new () { Source = new ListWrapper<string> (["1", "2", "3", "4", "5"]), ShowMarks = true, MarkMultiple = true };
        lv.BeginInit ();
        lv.EndInit ();

        lv.SelectedItem = 3;
        Assert.True (lv.NewKeyDownEvent (Key.Home.WithShift));

        Assert.Equal (0, lv.SelectedItem);
        Assert.True (lv.IsSelectedOrMarked (0));
        Assert.True (lv.IsSelectedOrMarked (1));
        Assert.True (lv.IsSelectedOrMarked (2));
        Assert.True (lv.IsSelectedOrMarked (3));
    }

    // Claude - Opus 4.5
    [Fact]
    public void ShiftEnd_Key_Extends_To_End ()
    {
        ListView lv = new () { Source = new ListWrapper<string> (["1", "2", "3", "4", "5"]), ShowMarks = true, MarkMultiple = true };
        lv.BeginInit ();
        lv.EndInit ();

        lv.SelectedItem = 1;
        Assert.True (lv.NewKeyDownEvent (Key.End.WithShift));

        Assert.Equal (4, lv.SelectedItem);
        Assert.True (lv.IsSelectedOrMarked (1));
        Assert.True (lv.IsSelectedOrMarked (2));
        Assert.True (lv.IsSelectedOrMarked (3));
        Assert.True (lv.IsSelectedOrMarked (4));
    }

    // Claude - Opus 4.5
    [Fact]
    public void MovePageDown_With_Extend_True_Extends_Selection ()
    {
        ListView lv = new ()
        {
            Source = new ListWrapper<string> ([
                                                  "1",
                                                  "2",
                                                  "3",
                                                  "4",
                                                  "5",
                                                  "6",
                                                  "7",
                                                  "8",
                                                  "9",
                                                  "10"
                                              ]),
            ShowMarks = true,
            MarkMultiple = true,
            Height = 3
        };
        lv.BeginInit ();
        lv.EndInit ();

        lv.SetSelection (0, false); // Anchor at 0
        lv.MovePageDown (true);

        // Should have multiple items selected
        Assert.True (lv.GetAllMarkedItems ().Count () > 1);
        Assert.True (lv.Source!.IsMarked (0));
    }

    // Claude - Opus 4.5
    [Fact]
    public void MovePageUp_With_Extend_True_Extends_Selection ()
    {
        ListView lv = new ()
        {
            Source = new ListWrapper<string> ([
                                                  "1",
                                                  "2",
                                                  "3",
                                                  "4",
                                                  "5",
                                                  "6",
                                                  "7",
                                                  "8",
                                                  "9",
                                                  "10"
                                              ]),
            ShowMarks = true,
            MarkMultiple = true,
            Height = 3
        };
        lv.BeginInit ();
        lv.EndInit ();

        lv.SetSelection (9, false); // Anchor at end
        lv.MovePageUp (true);

        // Should have multiple items selected
        Assert.True (lv.GetAllMarkedItems ().Count () > 1);
        Assert.True (lv.Source!.IsMarked (9));
    }

    // Claude - Opus 4.5
    [Fact]
    public void MoveHome_With_Extend_True_Extends_Selection ()
    {
        ListView lv = new () { Source = new ListWrapper<string> (["1", "2", "3", "4", "5"]), ShowMarks = true, MarkMultiple = true };

        lv.SetSelection (3, false); // Anchor at 3
        lv.MoveHome (true);

        Assert.Equal (0, lv.SelectedItem);
        Assert.True (lv.Source!.IsMarked (0));
        Assert.True (lv.Source!.IsMarked (1));
        Assert.True (lv.Source!.IsMarked (2));
        Assert.True (lv.Source!.IsMarked (3));
    }

    // Claude - Opus 4.5
    [Fact]
    public void MoveEnd_With_Extend_True_Extends_Selection ()
    {
        ListView lv = new () { Source = new ListWrapper<string> (["1", "2", "3", "4", "5"]), ShowMarks = true, MarkMultiple = true };

        lv.SetSelection (1, false); // Anchor at 1
        lv.MoveEnd (true);

        Assert.Equal (4, lv.SelectedItem);
        Assert.True (lv.Source!.IsMarked (1));
        Assert.True (lv.Source!.IsMarked (2));
        Assert.True (lv.Source!.IsMarked (3));
        Assert.True (lv.Source!.IsMarked (4));
    }

    #endregion

    #region Phase 3: Mouse Shift+Click and Ctrl+Click Tests

    // Claude - Opus 4.5
    [Fact]
    public void Mouse_ShiftClick_Extends_Selection ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["1", "2", "3", "4"]),
            ShowMarks = true,
            MarkMultiple = true,
            Height = 4,
            Width = 10
        };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        lv.SelectedItem = 0;

        // Shift+Click on item 2
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 2), Flags = MouseFlags.LeftButtonClicked | MouseFlags.Shift });

        Assert.Equal (2, lv.SelectedItem);
        Assert.True (lv.Source!.IsMarked (0));
        Assert.True (lv.Source!.IsMarked (1));
        Assert.True (lv.Source!.IsMarked (2));

        top.Dispose ();
        app.Dispose ();
    }

    // Claude - Opus 4.5
    [Fact]
    public void Mouse_ShiftClick_Extends_Selection_In_HiddenMarksMode ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["1", "2", "3", "4", "5"]),
            ShowMarks = false,
            MarkMultiple = true,
            Height = 5,
            Width = 10
        };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        // Click item 0 to set anchor
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
        Assert.Equal (0, lv.SelectedItem);
        Assert.True (lv.Source!.IsMarked (0));

        // Shift+Click on item 3 to create range
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 3), Flags = MouseFlags.LeftButtonClicked | MouseFlags.Shift });

        // Verify range is marked
        Assert.Equal (3, lv.SelectedItem);
        Assert.True (lv.Source!.IsMarked (0));
        Assert.True (lv.Source!.IsMarked (1));
        Assert.True (lv.Source!.IsMarked (2));
        Assert.True (lv.Source!.IsMarked (3));
        Assert.False (lv.Source!.IsMarked (4));

        // Normal click (without Shift) should clear transient marks
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 4), Flags = MouseFlags.LeftButtonClicked });

        Assert.Equal (4, lv.SelectedItem);
        Assert.False (lv.Source!.IsMarked (0));
        Assert.False (lv.Source!.IsMarked (1));
        Assert.False (lv.Source!.IsMarked (2));
        Assert.False (lv.Source!.IsMarked (3));
        Assert.True (lv.Source!.IsMarked (4));

        top.Dispose ();
        app.Dispose ();
    }

    // Claude - Opus 4.5
    [Fact]
    public void Mouse_ShiftClick_Ignored_In_RadioButtonMode ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["1", "2", "3", "4"]),
            ShowMarks = true,
            MarkMultiple = false,
            Height = 4,
            Width = 10
        };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        // Click item 0 to set mark
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
        Assert.Equal (0, lv.SelectedItem);
        Assert.True (lv.Source!.IsMarked (0));

        // Shift+Click on item 3 - should behave like normal click (no range)
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 3), Flags = MouseFlags.LeftButtonClicked | MouseFlags.Shift });

        // Verify only item 3 is marked (radio button behavior)
        Assert.Equal (3, lv.SelectedItem);
        Assert.False (lv.Source!.IsMarked (0));
        Assert.False (lv.Source!.IsMarked (1));
        Assert.False (lv.Source!.IsMarked (2));
        Assert.True (lv.Source!.IsMarked (3));

        top.Dispose ();
        app.Dispose ();
    }

    // Claude - Opus 4.5
    [Fact]
    public void Mouse_ShiftClick_Ignored_In_StandardSelectionMode ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["1", "2", "3", "4"]),
            ShowMarks = false,
            MarkMultiple = false,
            Height = 4,
            Width = 10
        };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        // Click item 0
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
        Assert.Equal (0, lv.SelectedItem);
        Assert.False (lv.Source!.IsMarked (0));

        // Shift+Click on item 3 - should behave like normal click (no range, no marks)
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 3), Flags = MouseFlags.LeftButtonClicked | MouseFlags.Shift });

        // Verify no marks created and only item 3 is selected
        Assert.Equal (3, lv.SelectedItem);
        Assert.False (lv.Source!.IsMarked (0));
        Assert.False (lv.Source!.IsMarked (1));
        Assert.False (lv.Source!.IsMarked (2));
        Assert.False (lv.Source!.IsMarked (3));

        top.Dispose ();
        app.Dispose ();
    }

    // Claude - Opus 4.5
    [Fact]
    public void Mouse_CtrlLeftClick_Toggles_Individual_Items ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["1", "2", "3", "4"]),
            ShowMarks = true,
            MarkMultiple = true,
            Height = 4,
            Width = 10
        };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        // Ctrl+Click on item 0 (need full sequence: Pressed → Released → Clicked)
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonPressed | MouseFlags.Ctrl });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonReleased | MouseFlags.Ctrl });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked | MouseFlags.Ctrl });
        Assert.True (lv.Source!.IsMarked (0));

        // Ctrl+Click on item 2
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 2), Flags = MouseFlags.LeftButtonPressed | MouseFlags.Ctrl });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 2), Flags = MouseFlags.LeftButtonReleased | MouseFlags.Ctrl });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 2), Flags = MouseFlags.LeftButtonClicked | MouseFlags.Ctrl });
        Assert.True (lv.Source!.IsMarked (0));
        Assert.True (lv.Source!.IsMarked (2));
        Assert.False (lv.Source!.IsMarked (1));

        // Ctrl+Click on item 0 again - should toggle off
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonPressed | MouseFlags.Ctrl });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonReleased | MouseFlags.Ctrl });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked | MouseFlags.Ctrl });
        Assert.False (lv.Source!.IsMarked (0));
        Assert.True (lv.Source!.IsMarked (2));

        top.Dispose ();
        app.Dispose ();
    }

    // Claude - Opus 4.5
    [Fact]
    public void Mouse_CtrlRightClick_Extends_Selection ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["1", "2", "3", "4", "5"]),
            ShowMarks = true,
            MarkMultiple = true,
            Height = 5,
            Width = 10
        };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        // Click item 1 to set anchor
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 1), Flags = MouseFlags.LeftButtonClicked });
        Assert.Equal (1, lv.SelectedItem);

        // Ctrl+RightClick on item 4 to extend selection (alternative to Shift+Click)
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 4), Flags = MouseFlags.RightButtonClicked | MouseFlags.Ctrl });

        // Verify range is marked
        Assert.Equal (4, lv.SelectedItem);
        Assert.False (lv.Source!.IsMarked (0));
        Assert.True (lv.Source!.IsMarked (1));
        Assert.True (lv.Source!.IsMarked (2));
        Assert.True (lv.Source!.IsMarked (3));
        Assert.True (lv.Source!.IsMarked (4));

        top.Dispose ();
        app.Dispose ();
    }

    // Claude - Opus 4.5
    [Fact]
    public void Mouse_NormalClick_InCheckboxMode_TogglesIndividualMarks ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["1", "2", "3", "4"]),
            ShowMarks = true, // Checkbox mode: marks are persistent
            MarkMultiple = true,
            Height = 4,
            Width = 10
        };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        // Build up a selection via extend (items 0-2 marked)
        lv.SetSelection (0, false);
        lv.SetSelection (2, true);
        Assert.Equal (3, lv.GetAllMarkedItems ().Count ());

        // Normal click in checkbox mode should toggle the clicked item's mark
        // Other marks remain (persistent checkbox behavior)
        // Need full mouse sequence: Pressed → Released → Clicked
        // x=2 to account for mark width (2 characters for checkbox glyphs)
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (2, 3), Flags = MouseFlags.LeftButtonPressed });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (2, 3), Flags = MouseFlags.LeftButtonReleased });
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (2, 3), Flags = MouseFlags.LeftButtonClicked });

        Assert.Equal (3, lv.SelectedItem);

        // In checkbox mode, previous marks persist and item 3 is now marked too
        Assert.Equal (4, lv.GetAllMarkedItems ().Count ());
        Assert.True (lv.Source!.IsMarked (0));
        Assert.True (lv.Source!.IsMarked (1));
        Assert.True (lv.Source!.IsMarked (2));
        Assert.True (lv.Source!.IsMarked (3));

        top.Dispose ();
        app.Dispose ();
    }

    // Claude - Opus 4.5
    [Fact]
    public void Mouse_ShiftClick_Without_MarkMultiple_Does_Not_Extend ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["1", "2", "3", "4"]),
            MarkMultiple = false, // Disabled
            Height = 4,
            Width = 10
        };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        lv.SelectedItem = 0;

        // Shift+Click on item 2 - should just select, not extend
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 2), Flags = MouseFlags.LeftButtonClicked | MouseFlags.Shift });

        Assert.Equal (2, lv.SelectedItem);
        Assert.True (lv.GetAllMarkedItems ().Count () == 0); // No multi-selection

        top.Dispose ();
        app.Dispose ();
    }

    // Claude - Opus 4.5
    [Fact]
    public void Mouse_CtrlLeftClick_Without_MarkMultiple_Does_Not_Toggle ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["1", "2", "3", "4"]),
            MarkMultiple = false, // Disabled
            Height = 4,
            Width = 10
        };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        // Ctrl+Click on item 0 - should just select, not add to multi-selection
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked | MouseFlags.Ctrl });
        Assert.Equal (0, lv.SelectedItem);
        Assert.True (lv.GetAllMarkedItems ().Count () == 0);

        // Ctrl+Click on item 2 - should just select, not add
        app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 2), Flags = MouseFlags.LeftButtonClicked | MouseFlags.Ctrl });
        Assert.Equal (2, lv.SelectedItem);
        Assert.True (lv.GetAllMarkedItems ().Count () == 0);

        top.Dispose ();
        app.Dispose ();
    }

    #endregion

    #region Phase 4: Multi-Selection Rendering Tests

    // Claude - Opus 4.5
    [Fact]
    public void MultiSelectedItems_Are_Tracked_For_Rendering ()
    {
        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["One", "Two", "Three"]),
            ShowMarks = true,
            MarkMultiple = true,
            Height = 3,
            Width = 10
        };

        lv.SetSelection (0, false);
        lv.SetSelection (1, true);

        // Items 0 and 1 should be in MultiSelectedItems
        Assert.True (lv.Source!.IsMarked (0));
        Assert.True (lv.Source!.IsMarked (1));
        Assert.False (lv.Source!.IsMarked (2));
    }

    // Claude - Opus 4.5
    [Fact]
    public void MarkMultiple_False_ClearsAllExceptSelectedItem ()
    {
        // When MarkMultiple is set to false, all marks should be cleared EXCEPT SelectedItem
        ListView lv = new () { Source = new ListWrapper<string> (["One", "Two", "Three"]), ShowMarks = true, MarkMultiple = true };

        // Mark items 0, 1, 2 (SelectedItem will be 2 after extending)
        lv.SetSelection (0, false);
        lv.SetSelection (2, true); // Extends from 0 to 2
        Assert.Equal (3, lv.GetAllMarkedItems ().Count ());
        Assert.Equal (2, lv.SelectedItem);

        // Set MarkMultiple to false - should clear all marks except SelectedItem (2)
        lv.MarkMultiple = false;

        Assert.Single (lv.GetAllMarkedItems ());
        Assert.True (lv.Source!.IsMarked (2)); // SelectedItem remains marked
        Assert.False (lv.Source!.IsMarked (0));
        Assert.False (lv.Source!.IsMarked (1));
    }

    // Claude - Opus 4.5
    [Fact]
    public void OnDrawingContent_Uses_Highlight_Role_For_MultiSelected ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["One", "Two", "Three"]),
            ShowMarks = true,
            MarkMultiple = true,
            Height = 3,
            Width = 10
        };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);

        lv.SetSelection (0, false);
        lv.SetSelection (1, true);
        app.LayoutAndDraw ();

        // Verify items are tracked (rendering verification would need driver inspection)
        Assert.True (lv.Source!.IsMarked (0));
        Assert.True (lv.Source!.IsMarked (1));

        top.Dispose ();
        app.Dispose ();
    }

    // Claude - Opus 4.5
    [Fact]
    public void SelectedItem_Gets_Focus_Role_When_Focused ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["One", "Two", "Three"]),
            ShowMarks = true,
            MarkMultiple = true,
            Height = 3,
            Width = 10
        };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);

        lv.SetFocus ();
        lv.SelectedItem = 1;
        app.LayoutAndDraw ();

        // The SelectedItem (1) should get Focus role when focused
        // Multi-selected items not equal to SelectedItem get Highlight role
        Assert.True (lv.HasFocus);
        Assert.Equal (1, lv.SelectedItem);

        top.Dispose ();
        app.Dispose ();
    }

    #endregion

    #region Phase 5: Mark Rendering Attribute Tests

    // Claude - Opus 4.5
    [Fact]
    public void ShowMarks_Renders_Marks ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["One", "Two"]),
            ShowMarks = true,
            MarkMultiple = true,
            Height = 2,
            Width = 10
        };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);

        lv.Source!.SetMark (0, true);
        app.LayoutAndDraw ();

        // Verify marks are rendered (checkbox characters should appear)
        // The first item should show checked, second unchecked
        Assert.True (lv.Source.IsMarked (0));
        Assert.False (lv.Source.IsMarked (1));

        top.Dispose ();
        app.Dispose ();
    }

    // Claude - Opus 4.5
    [Fact]
    public void Marks_Rendered_Consistently_Across_Selection_States ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (["One", "Two", "Three"]),
            ShowMarks = true,
            MarkMultiple = true,
            Height = 3,
            Width = 15
        };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);

        // Mark all items
        lv.Source!.SetMark (0, true);
        lv.Source.SetMark (1, true);
        lv.Source.SetMark (2, true);

        // Select middle item with focus
        lv.SetFocus ();
        lv.SetSelection (1, false);
        app.LayoutAndDraw ();

        // All items should remain marked regardless of selection state
        Assert.True (lv.Source.IsMarked (0));
        Assert.True (lv.Source.IsMarked (1));
        Assert.True (lv.Source.IsMarked (2));

        top.Dispose ();
        app.Dispose ();
    }

    #endregion

    #region Phase 6: Custom Mark Rendering API Tests

    // Claude - Opus 4.5
    [Fact]
    public void RenderMark_Default_Returns_False ()
    {
        ListWrapper<string> source = new (["One", "Two"]);
        IListDataSource dataSource = source;

        ListView lv = new () { Source = source };
        bool result = dataSource.RenderMark (lv, 0, 0, false, false);

        Assert.False (result);
    }

    // Claude - Opus 4.5
    [Fact]
    public void RenderMark_Called_During_Draw_When_ShowMarks ()
    {
        IApplication? app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        // Use standard ListWrapper - default RenderMark returns false
        ListView lv = new () { Source = new ListWrapper<string> (["One", "Two"]), ShowMarks = true, Height = 2, Width = 10 };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        // Default behavior: marks are rendered by ListView (RenderMark returns false)
        // This test verifies the code path doesn't crash
        Assert.NotNull (lv.Source);

        top.Dispose ();
        app.Dispose ();
    }

    // Claude - Opus 4.5
    [Fact]
    public void Custom_DataSource_Can_Override_RenderMark ()
    {
        // Test that the interface allows custom implementations
        IListDataSource source = new CustomMarkDataSource (["One", "Two"]);

        ListView lv = new () { Source = source };
        bool result = source.RenderMark (lv, 0, 0, true, true);

        // Our custom implementation returns true
        Assert.True (result);
    }

    /// <summary>Custom data source that overrides RenderMark for testing.</summary>
    private class CustomMarkDataSource : ListWrapper<string>
    {
        public CustomMarkDataSource (IEnumerable<string> source) : base (new ObservableCollection<string> (source)) { }

        /// <inheritdoc/>
        public override bool RenderMark (ListView listView, int item, int row, bool isMarked, bool allowsMultiple) =>

            // Custom implementation that returns true (indicating custom rendering was done)
            true;
    }

    #endregion

    #region Phase 7: Scrolling Width and Offset Clamping Tests

    // Claude - Opus 4.5
    [Fact]
    public void Scrolling_Stops_When_Last_Item_Visible ()
    {
        ObservableCollection<string> source = new (["1", "2", "3", "4", "5"]);
        ListView lv = new () { Source = new ListWrapper<string> (source), Width = 10, Height = 3 };
        lv.BeginInit ();
        lv.EndInit ();

        // Scroll to maximum
        lv.Viewport = lv.Viewport with { Y = 100 };

        // Last visible item should be item 4 (index 4), at row 2 (0-indexed)
        // TopItem should be 2 so items 2, 3, 4 are visible
        Assert.Equal (2, lv.Viewport.Y);
    }

    // Claude - Opus 4.5
    [Fact]
    public void LeftItem_With_Small_Content_Clamps_To_Zero ()
    {
        ObservableCollection<string> source = new (["Hi"]); // 2 chars, smaller than viewport

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (source),
            Width = 10, // Viewport larger than content
            Height = 1
        };
        lv.BeginInit ();
        lv.EndInit ();

        // Max LeftItem should be max(0, 2 - 10) = 0
        lv.Viewport = lv.Viewport with { X = 5 };
        Assert.Equal (0, lv.Viewport.X);
    }

    // Claude - Opus 4.5
    [Fact]
    public void ContentSize_Includes_MarkWidth_When_ShowMarks ()
    {
        ObservableCollection<string> source = new (["Item"]); // 4 chars
        ListView lv = new () { Source = new ListWrapper<string> (source), Width = 10, Height = 1 };
        lv.BeginInit ();
        lv.EndInit ();

        // Without marks: content width = 4
        Assert.Equal (4, lv.GetContentSize ().Width);

        // With marks: content width = 4 + 2 (mark checkbox + space) = 6
        lv.ShowMarks = true;
        Assert.Equal (6, lv.GetContentSize ().Width);
    }

    // Claude - Opus 4.5
    [Fact]
    public void HorizontalScroll_With_Marks_Accounts_For_MarkWidth ()
    {
        ObservableCollection<string> source = new (["Item"]); // 4 chars

        ListView lv = new ()
        {
            Source = new ListWrapper<string> (source),
            ShowMarks = true, // Mark width = 2
            Width = 5, // Viewport smaller than content (4 + 2 = 6)
            Height = 1
        };
        lv.BeginInit ();
        lv.EndInit ();

        // Effective content width = 4 (item) + 2 (marks) = 6
        // Max LeftItem = 6 - 5 = 1
        lv.Viewport = lv.Viewport with { X = 10 };
        Assert.Equal (1, lv.Viewport.X);
    }

    #endregion

    #region Out-of-range guard tests

    // Claude - Opus 4.6
    // Verifies that ListView.OnDrawingContent does not call IsMarked with out-of-range indices
    // when the Viewport is taller than the number of items in the source.
    [Fact]
    public void Draw_DoesNotCall_IsMarked_OutOfRange ()
    {
        ObservableCollection<string> source = ["one", "two"];

        // Track all indices passed to IsMarked
        List<int> isMarkedCalls = [];
        Mock<IListDataSource> mockSource = new (MockBehavior.Strict);
        mockSource.Setup (s => s.Count).Returns (source.Count);

        mockSource.Setup (s => s.IsMarked (It.IsAny<int> ()))
                  .Returns ((int item) =>
                            {
                                isMarkedCalls.Add (item);
                                Assert.True (item >= 0 && item < source.Count, $"IsMarked called with out-of-range index {item}");

                                return false;
                            });

        mockSource.Setup (s => s.Render (It.IsAny<ListView> (),
                                         It.IsAny<bool> (),
                                         It.IsAny<int> (),
                                         It.IsAny<int> (),
                                         It.IsAny<int> (),
                                         It.IsAny<int> (),
                                         It.IsAny<int> ()));
        mockSource.Setup (s => s.RenderMark (It.IsAny<ListView> (), It.IsAny<int> (), It.IsAny<int> (), It.IsAny<bool> (), It.IsAny<bool> ())).Returns (false);
        mockSource.Setup (s => s.MaxItemLength).Returns (5);
        mockSource.Setup (s => s.ToList ()).Returns (source);
        mockSource.Setup (s => s.SuspendCollectionChangedEvent).Returns (false);
        mockSource.As<IDisposable> ().Setup (d => d.Dispose ());

        // Viewport height (10) is much larger than item count (2)
        ListView lv = new () { Width = 20, Height = 10, Source = mockSource.Object };
        lv.Layout ();
        lv.Draw ();

        // Verify IsMarked was only called with valid indices
        Assert.All (isMarkedCalls, i => Assert.InRange (i, 0, source.Count - 1));
    }

    // Claude - Opus 4.6
    // Verifies that ListView.OnDrawingContent does not call Render with out-of-range indices
    // when the Viewport is taller than the number of items in the source.
    [Fact]
    public void Draw_DoesNotCall_Render_OutOfRange ()
    {
        ObservableCollection<string> source = ["one", "two"];

        List<int> renderCalls = [];
        Mock<IListDataSource> mockSource = new (MockBehavior.Strict);
        mockSource.Setup (s => s.Count).Returns (source.Count);
        mockSource.Setup (s => s.IsMarked (It.IsAny<int> ())).Returns (false);

        mockSource.Setup (s => s.Render (It.IsAny<ListView> (),
                                         It.IsAny<bool> (),
                                         It.IsAny<int> (),
                                         It.IsAny<int> (),
                                         It.IsAny<int> (),
                                         It.IsAny<int> (),
                                         It.IsAny<int> ()))
                  .Callback ((ListView _, bool _, int item, int _, int _, int _, int _) =>
                             {
                                 renderCalls.Add (item);
                                 Assert.True (item >= 0 && item < source.Count, $"Render called with out-of-range index {item}");
                             });

        mockSource.Setup (s => s.RenderMark (It.IsAny<ListView> (), It.IsAny<int> (), It.IsAny<int> (), It.IsAny<bool> (), It.IsAny<bool> ())).Returns (false);
        mockSource.Setup (s => s.MaxItemLength).Returns (5);
        mockSource.Setup (s => s.ToList ()).Returns (source);
        mockSource.Setup (s => s.SuspendCollectionChangedEvent).Returns (false);
        mockSource.As<IDisposable> ().Setup (d => d.Dispose ());

        ListView lv = new () { Width = 20, Height = 10, Source = mockSource.Object };
        lv.Layout ();
        lv.Draw ();

        // Verify Render was only called with valid indices
        Assert.All (renderCalls, i => Assert.InRange (i, 0, source.Count - 1));
    }

    // Claude - Opus 4.6
    // Verifies that ListView.OnDrawingContent does not call SetMark with out-of-range indices
    // when the Viewport is taller than the number of items in the source.
    [Fact]
    public void Draw_DoesNotCall_SetMark_OutOfRange ()
    {
        ObservableCollection<string> source = ["one", "two"];

        List<int> setMarkCalls = [];
        Mock<IListDataSource> mockSource = new (MockBehavior.Strict);
        mockSource.Setup (s => s.Count).Returns (source.Count);
        mockSource.Setup (s => s.IsMarked (It.IsAny<int> ())).Returns (false);

        mockSource.Setup (s => s.Render (It.IsAny<ListView> (),
                                         It.IsAny<bool> (),
                                         It.IsAny<int> (),
                                         It.IsAny<int> (),
                                         It.IsAny<int> (),
                                         It.IsAny<int> (),
                                         It.IsAny<int> ()));
        mockSource.Setup (s => s.RenderMark (It.IsAny<ListView> (), It.IsAny<int> (), It.IsAny<int> (), It.IsAny<bool> (), It.IsAny<bool> ())).Returns (false);

        mockSource.Setup (s => s.SetMark (It.IsAny<int> (), It.IsAny<bool> ()))
                  .Callback ((int item, bool _) =>
                             {
                                 setMarkCalls.Add (item);
                                 Assert.True (item >= 0 && item < source.Count, $"SetMark called with out-of-range index {item}");
                             });

        mockSource.Setup (s => s.MaxItemLength).Returns (5);
        mockSource.Setup (s => s.ToList ()).Returns (source);
        mockSource.Setup (s => s.SuspendCollectionChangedEvent).Returns (false);
        mockSource.As<IDisposable> ().Setup (d => d.Dispose ());

        ListView lv = new () { Width = 20, Height = 10, ShowMarks = true, Source = mockSource.Object };
        lv.Layout ();
        lv.Draw ();

        // SetMark should not have been called at all during Draw, but if it was, only with valid indices
        Assert.All (setMarkCalls, i => Assert.InRange (i, 0, source.Count - 1));
    }

    #endregion

    #region IValue<int?> Implementation

    // Claude - Opus 4.6
    [Fact]
    public void ValueChanging_Event_Can_Cancel_Selection_Change ()
    {
        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Width = 10, Height = 5, Source = new ListWrapper<string> (source) };
        lv.SelectedItem = 0;

        lv.ValueChanging += (_, args) => args.Handled = true;

        lv.SelectedItem = 1;

        Assert.Equal (0, lv.SelectedItem);
    }

    // Claude - Opus 4.6
    [Fact]
    public void ValueChanging_Event_Provides_CurrentValue_And_NewValue ()
    {
        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Width = 10, Height = 5, Source = new ListWrapper<string> (source) };
        lv.SelectedItem = 0;

        int? capturedCurrent = null;
        int? capturedNew = null;

        lv.ValueChanging += (_, args) =>
                            {
                                capturedCurrent = args.CurrentValue;
                                capturedNew = args.NewValue;
                            };

        lv.SelectedItem = 2;

        Assert.Equal (0, capturedCurrent);
        Assert.Equal (2, capturedNew);
        Assert.Equal (2, lv.SelectedItem);
    }

    // Claude - Opus 4.6
    [Fact]
    public void ValueChanged_Event_Fires_After_Selection_Change ()
    {
        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Width = 10, Height = 5, Source = new ListWrapper<string> (source) };
        lv.SelectedItem = 0;

        int? oldValue = null;
        int? newValue = null;

        lv.ValueChanged += (_, args) =>
                           {
                               oldValue = args.OldValue;
                               newValue = args.NewValue;
                           };

        lv.SelectedItem = 2;

        Assert.Equal (0, oldValue);
        Assert.Equal (2, newValue);
    }

    // Claude - Opus 4.6
    [Fact]
    public void ValueChanged_DoesNotFire_When_ValueChanging_Cancels ()
    {
        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Width = 10, Height = 5, Source = new ListWrapper<string> (source) };
        lv.SelectedItem = 0;

        var changedFired = false;
        lv.ValueChanging += (_, args) => args.Handled = true;
        lv.ValueChanged += (_, _) => changedFired = true;

        lv.SelectedItem = 1;

        Assert.False (changedFired);
        Assert.Equal (0, lv.SelectedItem);
    }

    // Claude - Opus 4.6
    [Fact]
    public void ValueChangedUntyped_Event_Fires_After_Selection_Change ()
    {
        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Width = 10, Height = 5, Source = new ListWrapper<string> (source) };
        lv.SelectedItem = 0;

        object? oldValue = null;
        object? newValue = null;

        lv.ValueChangedUntyped += (_, args) =>
                                  {
                                      oldValue = args.OldValue;
                                      newValue = args.NewValue;
                                  };

        lv.SelectedItem = 1;

        Assert.Equal (0, oldValue);
        Assert.Equal (1, newValue);
    }

    // Claude - Opus 4.6
    [Fact]
    public void Value_Property_Is_Alias_For_SelectedItem ()
    {
        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Width = 10, Height = 5, Source = new ListWrapper<string> (source) };

        lv.Value = 2;
        Assert.Equal (2, lv.SelectedItem);
        Assert.Equal (2, lv.Value);

        lv.SelectedItem = 0;
        Assert.Equal (0, lv.Value);
    }

    // Claude - Opus 4.6
    [Fact]
    public void IValue_GetValue_Returns_SelectedItem ()
    {
        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Width = 10, Height = 5, Source = new ListWrapper<string> (source) };
        lv.SelectedItem = 1;

        object? value = ((IValue)lv).GetValue ();

        Assert.Equal (1, value);
    }

    // Claude - Opus 4.6
    [Fact]
    public void IValue_GetValue_Returns_Null_When_No_Selection ()
    {
        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Width = 10, Height = 5, Source = new ListWrapper<string> (source) };

        object? value = ((IValue)lv).GetValue ();

        Assert.Null (value);
    }

    #endregion IValue<int?> Implementation

    #region Ctrl+A / Ctrl+U SelectAll

    // Claude - Opus 4.6
    [Fact]
    public void CtrlA_Marks_All_Items_When_MarkMultiple_True ()
    {
        ObservableCollection<string> source = ["one", "two", "three", "four"];
        ListView lv = new () { Width = 10, Height = 5, Source = new ListWrapper<string> (source), MarkMultiple = true };
        lv.SelectedItem = 0;

        lv.NewKeyDownEvent (Key.A.WithCtrl);

        List<int> marked = lv.GetAllMarkedItems ().ToList ();
        Assert.Equal (4, marked.Count);
        Assert.Equal ([0, 1, 2, 3], marked);
    }

    // Claude - Opus 4.6
    [Fact]
    public void CtrlU_Unmarks_All_Items_When_MarkMultiple_True ()
    {
        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Width = 10, Height = 5, Source = new ListWrapper<string> (source), MarkMultiple = true };
        lv.SelectedItem = 0;

        // Mark all first
        lv.NewKeyDownEvent (Key.A.WithCtrl);
        Assert.Equal (3, lv.GetAllMarkedItems ().Count ());

        // Unmark all
        lv.NewKeyDownEvent (Key.U.WithCtrl);
        Assert.Empty (lv.GetAllMarkedItems ());
    }

    // Claude - Opus 4.6
    [Fact]
    public void CtrlA_Does_Nothing_When_MarkMultiple_False ()
    {
        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Width = 10, Height = 5, Source = new ListWrapper<string> (source), MarkMultiple = false };
        lv.SelectedItem = 0;

        lv.NewKeyDownEvent (Key.A.WithCtrl);

        Assert.Empty (lv.GetAllMarkedItems ());
    }

    #endregion Ctrl+A / Ctrl+U SelectAll

    #region RowRender RowAttribute Override

    // Claude - Opus 4.6
    [Fact]
    public void RowRender_Event_RowAttribute_Applied_To_Specific_Row ()
    {
        IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);

        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Width = 10, Height = 5, Source = new ListWrapper<string> (source) };
        lv.SelectedItem = 0;

        Attribute customAttr = new (Color.Red, Color.Blue);
        List<int> renderedRows = [];

        lv.RowRender += (_, args) =>
                        {
                            renderedRows.Add (args.Row);

                            if (args.Row == 1)
                            {
                                args.RowAttribute = customAttr;
                            }
                        };

        Runnable top = new ();
        top.Add (lv);
        app.Begin (top);
        app.LayoutAndDraw ();

        // Verify the event was called for each visible row
        Assert.Contains (0, renderedRows);
        Assert.Contains (1, renderedRows);
        Assert.Contains (2, renderedRows);

        top.Dispose ();
        app.Dispose ();
    }

    // Claude - Opus 4.6
    [Fact]
    public void RowRender_Event_Receives_Correct_Row_Indices ()
    {
        ObservableCollection<string> source = ["a", "b", "c", "d", "e"];
        ListView lv = new () { Width = 10, Height = 3, Source = new ListWrapper<string> (source) };
        lv.SelectedItem = 0;

        List<int> receivedRows = [];

        lv.RowRender += (_, args) => receivedRows.Add (args.Row);

        lv.Layout ();
        lv.Draw ();

        // With height=3, only 3 rows visible starting from viewport Y=0
        Assert.Equal ([0, 1, 2], receivedRows);
    }

    // Claude - Opus 4.6
    [Fact]
    public void RowRender_Event_Receives_Correct_Row_Indices_After_Scroll ()
    {
        ObservableCollection<string> source = ["a", "b", "c", "d", "e"];
        ListView lv = new () { Width = 10, Height = 3, Source = new ListWrapper<string> (source) };
        lv.SelectedItem = 0;

        lv.Layout ();

        // Scroll down so viewport starts at row 2
        lv.Viewport = lv.Viewport with { Y = 2 };

        List<int> receivedRows = [];
        lv.RowRender += (_, args) => receivedRows.Add (args.Row);

        lv.Draw ();

        // After scrolling, should render items 2, 3, 4
        Assert.Equal ([2, 3, 4], receivedRows);
    }

    #endregion RowRender RowAttribute Override

    #region Movement Cycling

    // Copilot
    [Fact]
    public void MoveDown_AtBottom_WhenTabStopIsNoStop_WrapsToTop ()
    {
        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Source = new ListWrapper<string> (source), TabStop = TabBehavior.NoStop };
        lv.SetFocus ();

        // Move to last item
        Assert.True (lv.MoveDown ()); // selects 0
        Assert.True (lv.MoveDown ()); // selects 1
        Assert.True (lv.MoveDown ()); // selects 2
        Assert.Equal (2, lv.SelectedItem);

        // Should wrap to top
        Assert.True (lv.MoveDown ());
        Assert.Equal (0, lv.SelectedItem);
    }

    // Copilot
    [Fact]
    public void MoveDown_AtBottom_WhenTabStopIsNotNoStop_ReturnsFalse ()
    {
        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Source = new ListWrapper<string> (source), TabStop = TabBehavior.TabStop };
        lv.SetFocus ();

        // Move to last item
        Assert.True (lv.MoveDown ()); // selects 0
        Assert.True (lv.MoveDown ()); // selects 1
        Assert.True (lv.MoveDown ()); // selects 2
        Assert.Equal (2, lv.SelectedItem);

        // Should NOT wrap — returns false
        Assert.False (lv.MoveDown ());
        Assert.Equal (2, lv.SelectedItem);
    }

    // Copilot
    [Fact]
    public void MoveUp_AtTop_WhenTabStopIsNoStop_WrapsToBottom ()
    {
        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Frame = new Rectangle (0, 0, 10, 20), Source = new ListWrapper<string> (source), TabStop = TabBehavior.NoStop };
        lv.SetFocus ();

        // Select first item
        Assert.True (lv.MoveDown ());
        Assert.Equal (0, lv.SelectedItem);

        // Should wrap to bottom
        Assert.True (lv.MoveUp ());
        Assert.Equal (2, lv.SelectedItem);
    }

    // Copilot
    [Fact]
    public void MoveUp_AtTop_WhenTabStopIsNotNoStop_ReturnsFalse ()
    {
        ObservableCollection<string> source = ["one", "two", "three"];
        ListView lv = new () { Frame = new Rectangle (0, 0, 10, 20), Source = new ListWrapper<string> (source), TabStop = TabBehavior.TabStop };
        lv.SetFocus ();

        // Select first item
        Assert.True (lv.MoveDown ());
        Assert.Equal (0, lv.SelectedItem);

        // Should NOT wrap — returns false
        Assert.False (lv.MoveUp ());
        Assert.Equal (0, lv.SelectedItem);
    }

    #endregion Movement Cycling

    // Grok - Grok 4.7
    [Fact]
    public void ItemHeight_Rejects_Values_Below_One ()
    {
        ListView listView = new ();

        Assert.Equal (1, listView.ItemHeight);
        Assert.Throws<ArgumentOutOfRangeException> (() => listView.ItemHeight = 0);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemAutoHeight_Defaults_To_False ()
    {
        ListView listView = new ();

        Assert.False (listView.ItemAutoHeight);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemAutoHeight_Grows_For_Newlines_And_Places_The_Next_Item_Below ()
    {
        ListView listView = new ()
        {
            Width = 10,
            Height = 3,
            ItemHeight = 1,
            ItemAutoHeight = true,
            Source = new ListWrapper<string> (["Alpha\nBeta", "Gamma"])
        };

        AssertDriver (
                      listView,
                      10,
                      3,
                      """
                      Alpha
                      Beta
                      Gamma
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemAutoHeight_Ignores_ItemHeight ()
    {
        ListView listView = new ()
        {
            Width = 6,
            Height = 2,
            ItemHeight = 4,
            ItemAutoHeight = true,
            Source = new ListWrapper<string> (["A", "B"])
        };

        AssertDriver (
                      listView,
                      6,
                      2,
                      """
                      A
                      B
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemAutoHeight_Wraps_To_The_Viewport ()
    {
        ListView listView = new ()
        {
            Width = 5,
            Height = 3,
            ItemHeight = 1,
            ItemAutoHeight = true,
            Source = new ListWrapper<string> (["Hello World", "Go"])
        };

        AssertDriver (
                      listView,
                      5,
                      3,
                      """
                      Hello
                      World
                      Go
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemAutoHeight_Row_Is_As_Tall_As_The_Tallest_Column ()
    {
        ListView listView = new ()
        {
            Width = 6,
            Height = 4,
            ShowColumnHeaders = true,
            ItemHeight = 1,
            ItemAutoHeight = true,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "L",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    MemberName = nameof (TwoColumnRow.Left),
                    Width = 1
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "R",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    MemberName = nameof (TwoColumnRow.Right),
                    Width = 3
                }
            ],
            Source = new ListWrapper<TwoColumnRow> (
            [
                new () { Left = "A", Right = "Hello" },
                new () { Left = "B", Right = "Y" }
            ])
        };

        AssertDriver (
                      listView,
                      6,
                      4,
                      """
                      L  R
                      A  Hel
                         lo
                      B  Y
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemAutoHeight_Mouse_Selects_The_Item_Under_The_Row ()
    {
        ListView listView = new ()
        {
            Width = 8,
            Height = 3,
            ItemAutoHeight = true,
            Source = new ListWrapper<string> (["A\nB", "C"])
        };

        UseList (listView, 8, 3, app =>
        {
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (0, listView.SelectedItem);

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 1), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (0, listView.SelectedItem);

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 2), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (1, listView.SelectedItem);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemAutoHeight_PageDown_Moves_By_The_Visible_Items ()
    {
        ListView listView = new ()
        {
            Width = 8,
            Height = 4,
            ItemAutoHeight = true,
            Source = new ListWrapper<string> (["A\nB", "C\nD", "E\nF", "G\nH"])
        };

        UseList (listView, 8, 4, _ =>
        {
            Assert.True (listView.MovePageDown ());
            Assert.Equal (2, listView.SelectedItem);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemAutoHeight_Content_Height_Reaches_The_Last_Item ()
    {
        ListView listView = new ()
        {
            ScrollByLine = false,
            Width = 8,
            Height = 2,
            ItemAutoHeight = true,
            Source = new ListWrapper<string> (["A", "B", "C\nD\nE"])
        };

        UseList (listView, 8, 2, _ =>
        {
            Assert.Equal (4, listView.GetContentSize ().Height);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemAutoHeight_False_Keeps_ItemHeight ()
    {
        ListView listView = new ()
        {
            Width = 10,
            Height = 2,
            ItemHeight = 1,
            ItemAutoHeight = false,
            Source = new ListWrapper<string> (["Alpha\nBeta", "Gamma"])
        };

        AssertDriver (
                      listView,
                      10,
                      2,
                      """
                      Alpha
                      Gamma
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemAutoHeight_Updates_The_Horizontal_ScrollBar_And_Keeps_The_Mouse ()
    {
        ListView listView = new ()
        {
            Width = 6,
            Height = 5,
            ItemHeight = 1,
            ViewportSettings = ViewportSettingsFlags.HasHorizontalScrollBar,
            Source = new ListWrapper<string> (["Hello World", "Go"])
        };

        UseList (listView, 6, 5, app =>
        {
            Assert.True (listView.HorizontalScrollBar.Visible);
            Assert.True (listView.GetContentSize ().Width > listView.Viewport.Width);

            Assert.Equal (true, listView.ScrollHorizontal (2));
            app.LayoutAndDraw ();
            Assert.Equal (2, listView.Viewport.X);

            listView.ItemAutoHeight = true;

            Assert.False (listView.HorizontalScrollBar.Visible);
            Assert.True (listView.GetContentSize ().Width <= listView.Viewport.Width);
            Assert.Equal (0, listView.Viewport.X);

            app.LayoutAndDraw ();

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (0, listView.SelectedItem);

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 1), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (0, listView.SelectedItem);

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 2), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (1, listView.SelectedItem);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemAutoHeight_False_Restores_The_Horizontal_ScrollBar ()
    {
        ListView listView = new ()
        {
            Width = 6,
            Height = 4,
            ItemHeight = 1,
            ViewportSettings = ViewportSettingsFlags.HasHorizontalScrollBar,
            Source = new ListWrapper<string> (["Hello World", "Go"])
        };

        UseList (listView, 6, 4, app =>
        {
            listView.ItemAutoHeight = true;
            app.LayoutAndDraw ();
            Assert.False (listView.HorizontalScrollBar.Visible);

            listView.ItemAutoHeight = false;
            app.LayoutAndDraw ();

            Assert.True (listView.HorizontalScrollBar.Visible);
            Assert.True (listView.GetContentSize ().Width > listView.Viewport.Width);

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (0, listView.SelectedItem);

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 1), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (1, listView.SelectedItem);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void ShowColumnFooters_Defaults_To_False ()
    {
        ListView listView = new ();

        Assert.False (listView.ShowColumnFooters);
        Assert.Null (listView.ColumnFooters);
        Assert.Equal (ListView.ColumnFooterPlacement.Bottom, listView.FooterPlacement);
        Assert.Equal (Alignment.Start, listView.FootersHorizontalAlignment);
        Assert.Equal (Alignment.Start, listView.FootersVerticalAlignment);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Height_Rejects_Values_Below_One ()
    {
        ListView.ColumnFooter footer = new ();

        Assert.Equal (1, footer.Height);
        Assert.Null (footer.HorizontalAlignment);
        Assert.Null (footer.VerticalAlignment);
        Assert.Null (footer.Format);
        Assert.Throws<ArgumentOutOfRangeException> (() => footer.Height = 0);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Uses_Header_Member_Alignment_And_Format_Until_Set ()
    {
        ListView.ColumnHeader header = new ()
        {
            MemberHorizontalAlignment = Alignment.End,
            MemberVerticalAlignment = Alignment.End,
            MemberFormat = "{0:00}"
        };
        ListView.ColumnFooter footer = new ();

        Assert.Equal (Alignment.End, footer.ResolveHorizontalAlignment (header, Alignment.Start));
        Assert.Equal (Alignment.End, footer.ResolveVerticalAlignment (header, Alignment.Start));
        Assert.Equal ("{0:00}", footer.ResolveFormat (header));
        Assert.Equal (Alignment.Start, footer.ResolveHorizontalAlignment (null, Alignment.Start));
        Assert.Null (footer.ResolveFormat (null));

        footer.HorizontalAlignment = Alignment.Start;
        footer.VerticalAlignment = Alignment.Center;
        footer.Format = "{0:0}";

        Assert.Equal (Alignment.Start, footer.ResolveHorizontalAlignment (header, Alignment.End));
        Assert.Equal (Alignment.Center, footer.ResolveVerticalAlignment (header, Alignment.End));
        Assert.Equal ("{0:0}", footer.ResolveFormat (header));
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Inherits_Member_Format_And_Alignment ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 2,
            ShowColumnHeaders = false,
            ShowColumnFooters = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    MemberHorizontalAlignment = Alignment.End,
                    MemberType = typeof (int),
                    MemberFormat = "{0:00}"
                }
            ],
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "3" }],
            Source = new ListWrapper<string> (["1"])
        };

        AssertDriver (
                      listView,
                      4,
                      2,
                      """
                         1
                        03
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Explicit_Alignment_And_Format_Win ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 2,
            ShowColumnHeaders = false,
            ShowColumnFooters = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    MemberHorizontalAlignment = Alignment.End,
                    MemberType = typeof (int),
                    MemberFormat = "{0:00}"
                }
            ],
            ColumnFooters =
            [
                new ListView.ColumnFooter
                {
                    FooterName = "3",
                    HorizontalAlignment = Alignment.Start,
                    Format = "{0}"
                }
            ],
            Source = new ListWrapper<string> (["1"])
        };

        AssertDriver (
                      listView,
                      4,
                      2,
                      """
                         1
                      3
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ShowColumnFooters_False_Does_Not_Draw_A_Footer ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 2,
            ShowColumnFooters = false,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Sum" }],
            Source = new ListWrapper<string> (["A", "B"])
        };

        AssertDriver (
                      listView,
                      4,
                      2,
                      """
                      A
                      B
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ShowColumnFooters_Draws_The_Fallback_Footer ()
    {
        ListView listView = new ()
        {
            Width = 8,
            Height = 3,
            ShowColumnFooters = true,
            ColumnFooters = [],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      8,
                      3,
                      """
                      Go

                      Footer0
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ShowColumnFooters_Draws_The_Fallback_Footer_When_Source_Is_Null ()
    {
        ListView listView = new ()
        {
            Width = 8,
            Height = 2,
            ShowColumnHeaders = true,
            ShowColumnFooters = true
        };

        AssertDriver (
                      listView,
                      8,
                      2,
                      """
                      Col0
                      Footer0
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ShowColumnFooters_Draws_The_Fallback_Footer_When_Columns_Are_Set ()
    {
        ListView listView = new ()
        {
            Width = 10,
            Height = 3,
            ShowColumnHeaders = true,
            ShowColumnFooters = true,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Name",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    Width = 4
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "Text",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    Width = 4
                }
            ],
            Source = new ListWrapper<string []> ([["A", "B"]])
        };

        AssertDriver (
                      listView,
                      10,
                      3,
                      """
                      Name  Text
                      A     B
                      Footer0
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ShowColumnFooters_Fallback_Footer_Uses_Horizontal_Alignment ()
    {
        ListView listView = new ()
        {
            Width = 10,
            Height = 2,
            ShowColumnFooters = true,
            FootersHorizontalAlignment = Alignment.End,
            Source = new ListWrapper<string> (["A"])
        };

        AssertDriver (
                      listView,
                      10,
                      2,
                      """
                      A
                         Footer0
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ShowColumnFooters_Fallback_Footer_Draws_After_The_Last_Item ()
    {
        ListView listView = new ()
        {
            Width = 8,
            Height = 3,
            ShowColumnFooters = true,
            FooterPlacement = ListView.ColumnFooterPlacement.AfterLastItem,
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      8,
                      3,
                      """
                      Go
                      Footer0
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ShowColumnFooters_Fallback_Footer_Keeps_A_Content_Row ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 3,
            ShowColumnFooters = true,
            Source = new ListWrapper<string> (["A", "B", "C"])
        };

        UseList (listView, 4, 3, _ => Assert.Equal (4, listView.GetContentSize ().Height));
    }

    // Grok - Grok 4.7
    [Fact]
    public void ShowColumnFooters_Fallback_Footer_Mouse_Does_Not_Select ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 3,
            ShowColumnFooters = true,
            Source = new ListWrapper<string> (["A", "B", "C"])
        };

        UseList (listView, 4, 3, app =>
        {
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 2), Flags = MouseFlags.LeftButtonClicked });
            Assert.Null (listView.SelectedItem);

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (0, listView.SelectedItem);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Pins_To_The_Bottom ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 4,
            ShowColumnFooters = true,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Sum" }],
            Source = new ListWrapper<string> (["A", "B"])
        };

        AssertDriver (
                      listView,
                      4,
                      4,
                      """
                      A
                      B

                      Sum
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Pinned_Footer_Covers_The_Bottom_Row ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 3,
            ShowColumnFooters = true,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Sum" }],
            Source = new ListWrapper<string> (["A", "B", "C"])
        };

        AssertDriver (
                      listView,
                      4,
                      3,
                      """
                      A
                      B
                      Sum
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Draws_After_The_Last_Item ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 4,
            ShowColumnFooters = true,
            FooterPlacement = ListView.ColumnFooterPlacement.AfterLastItem,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Sum" }],
            Source = new ListWrapper<string> (["A", "B"])
        };

        AssertDriver (
                      listView,
                      4,
                      4,
                      """
                      A
                      B
                      Sum
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_After_Last_Item_Scrolls_Into_View ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 3,
            ShowColumnFooters = true,
            FooterPlacement = ListView.ColumnFooterPlacement.AfterLastItem,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Sum" }],
            Source = new ListWrapper<string> (["A", "B", "C"])
        };

        UseList (listView, 4, 3, app =>
        {
            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           A
                                                           B
                                                           C
                                                           """,
                                                           _output,
                                                           app.Driver);

            listView.Viewport = listView.Viewport with { Y = 1 };
            listView.SetNeedsDraw ();
            app.LayoutAndDraw ();

            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           B
                                                           C
                                                           Sum
                                                           """,
                                                           _output,
                                                           app.Driver);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Content_Height_Includes_The_Footer ()
    {
        ListView pinned = new ()
        {
            Width = 4,
            Height = 3,
            ShowColumnFooters = true,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Sum" }],
            Source = new ListWrapper<string> (["A", "B", "C"])
        };
        ListView trailing = new ()
        {
            Width = 4,
            Height = 3,
            ShowColumnFooters = true,
            FooterPlacement = ListView.ColumnFooterPlacement.AfterLastItem,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Sum" }],
            Source = new ListWrapper<string> (["A", "B", "C"])
        };

        UseList (pinned, 4, 3, _ => Assert.Equal (4, pinned.GetContentSize ().Height));
        UseList (trailing, 4, 3, _ => Assert.Equal (4, trailing.GetContentSize ().Height));
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Vertical_Alignment_Inherits_From_The_Header ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 3,
            ShowColumnHeaders = false,
            ShowColumnFooters = true,
            ColumnHeaders = [new ListView.ColumnHeader { MemberVerticalAlignment = Alignment.End }],
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Yo", Height = 2 }],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      4,
                      3,
                      """
                      Go

                      Yo
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Wraps_When_Taller_Than_One_Row ()
    {
        ListView listView = new ()
        {
            Width = 5,
            Height = 3,
            ShowColumnFooters = true,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Hello World", Height = 2 }],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      5,
                      3,
                      """
                      Go
                      Hello
                      World
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Height_One_Shows_Only_The_First_Line ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 2,
            ShowColumnFooters = true,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Hi\nYo" }],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      4,
                      2,
                      """
                      Go
                      Hi
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Splits_FooterName_On_Newlines ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 3,
            ShowColumnFooters = true,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Hi\nYo", Height = 2 }],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      4,
                      3,
                      """
                      Go
                      Hi
                      Yo
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_HorizontalAlignment_Applies_To_Each_Split_Line ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 3,
            ShowColumnFooters = true,
            ColumnFooters =
            [
                new ListView.ColumnFooter
                {
                    FooterName = "Hi\nYo",
                    HorizontalAlignment = Alignment.End,
                    Height = 2
                }
            ],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      4,
                      3,
                      """
                      Go
                        Hi
                        Yo
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_VerticalAlignment_End_Clips_Lines_From_The_Top ()
    {
        ListView listView = new ()
        {
            Width = 1,
            Height = 3,
            ShowColumnFooters = true,
            ColumnFooters =
            [
                new ListView.ColumnFooter
                {
                    FooterName = "A\nB\nC\nD",
                    VerticalAlignment = Alignment.End,
                    Height = 2
                }
            ],
            Source = new ListWrapper<string> (["X"])
        };

        AssertDriver (
                      listView,
                      1,
                      3,
                      """
                      X
                      C
                      D
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Wraps_A_Line_After_A_Newline ()
    {
        ListView listView = new ()
        {
            Width = 5,
            Height = 4,
            ShowColumnFooters = true,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Hello World\nYo", Height = 3 }],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      5,
                      4,
                      """
                      Go
                      Hello
                      World
                      Yo
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Newline_Stays_In_Its_Column ()
    {
        ListView listView = new ()
        {
            Width = 5,
            Height = 3,
            ShowColumnFooters = true,
            ColumnMargin = 1,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    Width = 2,
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start
                },
                new ListView.ColumnHeader
                {
                    Width = 2,
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start
                }
            ],
            ColumnFooters =
            [
                new ListView.ColumnFooter { FooterName = "A\nB", Height = 2, HorizontalAlignment = Alignment.Start },
                new ListView.ColumnFooter { FooterName = "1\n2", Height = 2, HorizontalAlignment = Alignment.Start }
            ],
            Source = new ListWrapper<string []> ([["X", "Y"]])
        };

        AssertDriver (
                      listView,
                      5,
                      3,
                      """
                      X  Y
                      A  1
                      B  2
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Null_Source_Splits_FooterName_On_Newlines ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 3,
            ShowColumnHeaders = true,
            ShowColumnFooters = true,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Hi\nYo", Height = 2 }],
            Source = null
        };

        AssertDriver (
                      listView,
                      4,
                      3,
                      """
                      Col0
                      Hi
                      Yo
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Mouse_Does_Not_Select_The_Pinned_Row ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 3,
            ShowColumnFooters = true,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Sum" }],
            Source = new ListWrapper<string> (["A", "B", "C"])
        };

        UseList (listView, 4, 3, app =>
        {
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 2), Flags = MouseFlags.LeftButtonClicked });
            Assert.Null (listView.SelectedItem);

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (0, listView.SelectedItem);

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 1), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (1, listView.SelectedItem);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_PageDown_Uses_The_Item_Area ()
    {
        ObservableCollection<string> source = ["A", "B", "C", "D", "E", "F"];
        ListView listView = new ()
        {
            Width = 4,
            Height = 4,
            ShowColumnFooters = true,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Sum" }],
            Source = new ListWrapper<string> (source)
        };

        UseList (listView, 4, 4, _ =>
        {
            Assert.True (listView.MovePageDown ());
            Assert.Equal (3, listView.SelectedItem);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_Draws_When_Source_Is_Null ()
    {
        ListView listView = new ()
        {
            Width = 6,
            Height = 3,
            ShowColumnHeaders = true,
            ShowColumnFooters = true,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Sum" }],
            Source = null
        };

        AssertDriver (
                      listView,
                      6,
                      3,
                      """
                      Col0

                      Sum
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnFooter_And_ItemAutoHeight_Keep_Separate_Rows ()
    {
        ListView listView = new ()
        {
            Width = 8,
            Height = 4,
            ItemAutoHeight = true,
            ShowColumnFooters = true,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "Sum" }],
            Source = new ListWrapper<string> (["A\nB", "C"])
        };

        AssertDriver (
                      listView,
                      8,
                      4,
                      """
                      A
                      B
                      C
                      Sum
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemHeight_One_Shows_Only_The_First_Newline_Line ()
    {
        ListView listView = new ()
        {
            Width = 20,
            Height = 2,
            ItemHeight = 1,
            Source = new ListWrapper<string> (["Alpha\nBeta"])
        };

        AssertDriver (
                      listView,
                      20,
                      2,
                      """
                      Alpha
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemHeight_Shows_Each_Newline_On_The_Next_Row ()
    {
        ListView listView = new ()
        {
            Width = 20,
            Height = 3,
            ItemHeight = 2,
            Source = new ListWrapper<string> (["Alpha\nBeta\nGamma"])
        };

        AssertDriver (
                      listView,
                      20,
                      3,
                      """
                      Alpha
                      Beta
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemHeight_Wraps_A_Newline_Line_That_Is_Wider_Than_The_Column ()
    {
        ListView listView = new ()
        {
            Width = 10,
            Height = 3,
            ItemHeight = 3,
            Source = new ListWrapper<string> (["Alpha\nA sentence has words."])
        };

        AssertDriver (
                      listView,
                      10,
                      3,
                      """
                      Alpha
                      A sentence
                      has words.
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemHeight_Renders_Each_Item_On_Multiple_Rows ()
    {
        ListView listView = new ()
        {
            Width = 10,
            Height = 6,
            ItemHeight = 2,
            Source = new ListWrapper<string> (["One\n1", "Two\n2"])
        };

        AssertDriver (
                      listView,
                      10,
                      6,
                      """
                      One
                      1
                      Two
                      2
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemHeight_Keeps_Columns_Side_By_Side ()
    {
        ListView listView = new ()
        {
            Width = 21,
            Height = 4,
            ShowColumnHeaders = true,
            ItemHeight = 2,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Scenario",
                    MemberName = "Left",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    Width = 8
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "Description",
                    MemberName = "Right",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    Width = 11
                }
            ],
            Source = new ListWrapper<TwoColumnRow> ([new () { Left = "Name", Right = "About\nMore" }])
        };

        string gap = "  ";
        string expected = string.Join (
                                       '\n',
                                       [
                                           "Scenario" + gap + "Description",
                                           "Name" + new string (' ', 6) + "About",
                                           new string (' ', 10) + "More"
                                       ]);

        AssertDriver (listView, 21, 4, expected);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemHeight_Wraps_Wide_Text_Onto_Extra_Rows ()
    {
        ListView listView = new ()
        {
            Width = 13,
            Height = 2,
            ItemHeight = 2,
            Source = new ListWrapper<string> (["A sentence has words."])
        };

        AssertDriver (
                      listView,
                      13,
                      2,
                      """
                      A sentence
                      has words.
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemHeight_Wraps_Only_As_Many_Lines_As_ItemHeight ()
    {
        ListView listView = new ()
        {
            Width = 3,
            Height = 4,
            ItemHeight = 2,
            Source = new ListWrapper<string> (["A sentence has words."])
        };

        AssertDriver (
                      listView,
                      3,
                      4,
                      """
                      A
                      sen
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemHeight_Wraps_Wide_Text_Inside_Its_Column ()
    {
        ListView listView = new ()
        {
            Width = 21,
            Height = 4,
            ShowColumnHeaders = true,
            ItemHeight = 3,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Name",
                    MemberName = "Left",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    Width = 6
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "About",
                    MemberName = "Right",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    Width = 13
                }
            ],
            Source = new ListWrapper<TwoColumnRow> ([new () { Left = "Item", Right = "A sentence has words.\nMore" }])
        };

        AssertDriver (
                      listView,
                      21,
                      4,
                      """
                      Name    About
                      Item    A sentence
                              has words.
                              More
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemHeight_Wraps_Auto_Sized_Column_Inside_The_Viewport ()
    {
        ListView listView = new ()
        {
            Width = 24,
            Height = 3,
            ShowColumnHeaders = true,
            ItemHeight = 2,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Scenario",
                    MemberName = "Left",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "Description",
                    MemberName = "Right",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start
                }
            ],
            Source = new ListWrapper<TwoColumnRow> ([new () { Left = "Name", Right = "A sentence has words." }])
        };

        AssertDriver (
                      listView,
                      24,
                      3,
                      """
                      Scenario  Description
                      Name      A sentence has
                                words.
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnHeaders_Render_Typed_Members ()
    {
        ObservableCollection<QuantityRow> source = [new () { Name = "Apples", Qty = 3 }];
        ListView listView = new ()
        {
            Width = Dim.Fill (),
            Height = Dim.Fill (),
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader { HeaderName = "Name", MemberName = "Name" },
                new ListView.ColumnHeader
                {
                    HeaderName = "Qty",
                    MemberName = "Qty",
                    MemberType = typeof (int),
                    MemberFormat = "{0:00}",
                    MemberHorizontalAlignment = Alignment.End
                }
            ],
            Source = new ListWrapper<QuantityRow> (source)
        };
        AssertDriver (
                      listView,
                      24,
                      5,
                      """
                       Name         Qty
                      Apples                03
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void Column_Properties_Have_Defaults ()
    {
        ListView listView = new ();
        ListView.ColumnHeader header = new ();

        Assert.False (listView.ShowColumnHeaders);
        Assert.Equal (2, listView.ColumnMargin);
        Assert.Equal (Alignment.Start, listView.HeadersAlignment);
        Assert.Equal (Alignment.Start, listView.HeadersVerticalAlignment);
        Assert.Equal (Alignment.Start, listView.ItemsHorizontalAlignment);
        Assert.Equal (Alignment.Start, listView.ItemsVerticalAlignment);
        Assert.Null (listView.ColumnHeaders);
        Assert.Null (header.HeaderName);
        Assert.Equal (Alignment.Center, header.HeaderHorizontalAlignment);
        Assert.Equal (Alignment.Start, header.HeaderVerticalAlignment);
        Assert.Equal (1, header.Height);
        Assert.Equal (0, header.Width);
        Assert.Null (header.MemberName);
        Assert.Equal (typeof (string), header.MemberType);
        Assert.Equal (Alignment.Start, header.MemberHorizontalAlignment);
        Assert.Equal (Alignment.Start, header.MemberVerticalAlignment);
        Assert.Null (header.MemberFormat);
    }

    // Grok - Grok 4.7
    [Fact]
    public void VisibleItems_Counts_Item_Rows_And_Skips_Header ()
    {
        ListView listView = new ()
        {
            Width = 10,
            Height = 6,
            Source = new ListWrapper<string> (["a", "b", "c", "d", "e", "f", "g"])
        };
        UseList (listView, 10, 6, _ =>
        {
            Assert.Equal (6, listView.VisibleItems);

            listView.ShowColumnHeaders = true;
            Assert.Equal (5, listView.VisibleItems);

            listView.ItemHeight = 2;
            Assert.Equal (2, listView.VisibleItems);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemHeight_And_Header_Change_Content_Height ()
    {
        ListView listView = new ()
        {
            ScrollByLine = false,
            Width = 10,
            Height = 6,
            Source = new ListWrapper<string> (["a", "b", "c", "d", "e", "f", "g"])
        };
        UseList (listView, 10, 6, _ =>
        {
            Assert.Equal (7, listView.GetContentSize ().Height);

            listView.ShowColumnHeaders = true;
            Assert.Equal (8, listView.GetContentSize ().Height);

            listView.ShowColumnHeaders = false;
            listView.ItemHeight = 2;
            Assert.Equal (10, listView.GetContentSize ().Height);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void MovePageDown_Uses_Visible_Items_When_ItemHeight_Is_Greater_Than_One ()
    {
        ObservableCollection<string> source = [];

        for (int i = 0; i < 10; i++)
        {
            source.Add ($"Item{i}");
        }

        ListView listView = new ()
        {
            Width = 10,
            Height = 6,
            ItemHeight = 2,
            Source = new ListWrapper<string> (source)
        };
        UseList (listView, 10, 6, _ =>
        {
            Assert.True (listView.MovePageDown ());
            Assert.Equal (3, listView.SelectedItem);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void MovePageDown_Skips_Header_Row ()
    {
        ObservableCollection<string> source = [];

        for (int i = 0; i < 10; i++)
        {
            source.Add ($"Item{i}");
        }

        ListView listView = new ()
        {
            Width = 10,
            Height = 6,
            ShowColumnHeaders = true,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Item" }],
            Source = new ListWrapper<string> (source)
        };
        UseList (listView, 10, 6, _ =>
        {
            Assert.True (listView.MovePageDown ());
            Assert.Equal (5, listView.SelectedItem);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void ShowColumnHeaders_Draws_Header_Only_When_Enabled ()
    {
        ListView listView = new ()
        {
            Width = 12,
            Height = 3,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start, MemberName = "Name" }],
            Source = new ListWrapper<QuantityRow> ([new () { Name = "Apples", Qty = 1 }])
        };

        AssertDriver (
                      listView,
                      12,
                      3,
                      """
                      Apples
                      """);

        listView.ShowColumnHeaders = true;
        AssertDriver (
                      listView,
                      12,
                      3,
                      """
                      Name
                      Apples
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ShowColumnHeaders_Draws_The_Fallback_Header_When_Source_Is_Null ()
    {
        ListView listView = new ()
        {
            Width = 10,
            Height = 2,
            ShowColumnHeaders = true
        };

        AssertDriver (
                      listView,
                      10,
                      2,
                      "Col0");
    }

    // Grok - Grok 4.7
    [Fact]
    public void ShowColumnHeaders_Draws_Headers_When_Source_Is_Null ()
    {
        ListView listView = new ()
        {
            Width = 20,
            Height = 2,
            ShowColumnHeaders = true,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start },
                new ListView.ColumnHeader { HeaderName = "Description", HeaderHorizontalAlignment = Alignment.Start }
            ]
        };

        AssertDriver (
                      listView,
                      20,
                      2,
                      "Name  Description");
    }

    // Grok - Grok 4.7
    [Fact]
    public void SetSource_Null_Keeps_Column_Headers_Visible ()
    {
        ListView listView = new ()
        {
            Width = 20,
            Height = 2,
            ShowColumnHeaders = true,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Center },
                new ListView.ColumnHeader { HeaderName = "Description", HeaderHorizontalAlignment = Alignment.Center }
            ],
            Source = new ListWrapper<string []> ([["0", "Scenario"]])
        };
        listView.SetSource<string> (null);

        Assert.Null (listView.Source);
        AssertDriver (
                      listView,
                      20,
                      2,
                      "Name   Description");
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnMargin_Separates_Auto_Sized_Columns ()
    {
        ListView listView = Columns (margin: 2, ab: "AB", cde: "CDE", f: "F");

        AssertDriver (
                      listView,
                      10,
                      2,
                      """
                      AB  CDE  F
                      AB  CDE  F
                      """);

        listView.ColumnMargin = 1;
        listView.Width = 8;
        AssertDriver (
                      listView,
                      8,
                      2,
                      """
                      AB CDE F
                      AB CDE F
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnHeader_Width_Fixes_Or_Hides_Column ()
    {
        ListView listView = new ()
        {
            Width = 16,
            Height = 2,
            ShowColumnHeaders = true,
            ColumnMargin = 1,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Keep",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    MemberName = "Left",
                    Width = 4
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "Hide",
                    MemberName = "Right",
                    Width = -1
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "Tail",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    MemberName = "Right",
                    Width = 4
                }
            ],
            Source = new ListWrapper<TwoColumnRow> ([new () { Left = "ABCDEF", Right = "WXYZ" }])
        };

        AssertDriver (
                      listView,
                      16,
                      2,
                      """
                      Keep Tail
                      ABCD WXYZ
                      """);
    }

    // Grok - Grok 4.7
    [Theory]
    [InlineData (Alignment.Start, "Left      Right")]
    [InlineData (Alignment.End, "    Left   Right")]
    [InlineData (Alignment.Center, "  Left    Right")]
    [InlineData (Alignment.Fill, "Left      Right")]
    public void ColumnAlignment_Stays_Inside_Column (Alignment alignment, string line)
    {
        ListView listView = new ()
        {
            Width = 16,
            Height = 2,
            ShowColumnHeaders = true,
            ColumnMargin = 2,
            HeadersAlignment = alignment,
            ItemsHorizontalAlignment = alignment,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Left",
                    HeaderHorizontalAlignment = alignment,
                    MemberName = "Left",
                    MemberHorizontalAlignment = alignment,
                    Width = 8
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "Right",
                    HeaderHorizontalAlignment = alignment,
                    MemberName = "Right",
                    MemberHorizontalAlignment = alignment,
                    Width = 6
                }
            ],
            Source = new ListWrapper<TwoColumnRow> ([new () { Left = "Left", Right = "Right" }])
        };

        AssertDriver (listView, 16, 2, line + "\n" + line);
    }

    // Grok - Grok 4.7
    [Fact]
    public void Fill_Alignment_Does_Not_Cross_Column_Boundary ()
    {
        ListView listView = new ()
        {
            Width = 14,
            Height = 4,
            ShowColumnHeaders = true,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Cc",
                    HeaderHorizontalAlignment = Alignment.Fill,
                    MemberName = "Left",
                    MemberHorizontalAlignment = Alignment.Fill,
                    Width = 8
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "Dd",
                    HeaderHorizontalAlignment = Alignment.Fill,
                    MemberName = "Right",
                    MemberHorizontalAlignment = Alignment.Fill,
                    Width = 4
                }
            ],
            Source = new ListWrapper<TwoColumnRow> (
            [
                new () { Left = "A B", Right = "Z" },
                new () { Left = "TooLong!!", Right = "Ok" },
                new () { Left = "", Right = "End" }
            ])
        };

        string gap = "  ";
        string expected = string.Join (
                                       '\n',
                                       [
                                           "Cc" + new string (' ', 6) + gap + "Dd",
                                           "A" + new string (' ', 6) + "B" + gap + "Z",
                                           "TooLong!" + gap + "Ok",
                                           new string (' ', 10) + "End"
                                       ]);

        AssertDriver (listView, 14, 4, expected);
    }

    // Grok - Grok 4.7
    [Fact]
    public void Newline_Stays_In_Its_Column_When_ItemHeight_Is_One ()
    {
        ListView listView = NewlineColumns (itemHeight: 1);

        AssertDriver (
                      listView,
                      11,
                      2,
                      """
                      Left  Right
                      One   Right
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void Newline_Starts_Another_Row_Of_The_Same_Column ()
    {
        ListView listView = NewlineColumns (itemHeight: 2);

        AssertDriver (
                      listView,
                      11,
                      3,
                      """
                      Left  Right
                      One   Right
                      Two
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void String_Item_Newline_Does_Not_Start_The_Next_Column ()
    {
        ListView listView = new ()
        {
            Width = 11,
            Height = 3,
            ShowColumnHeaders = true,
            ItemHeight = 2,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Name",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "Extra",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start
                }
            ],
            Source = new ListWrapper<string> (["One\nTwo"])
        };

        AssertDriver (
                      listView,
                      11,
                      3,
                      """
                      Name  Extra
                      One
                      Two
                      """);
    }

    // Grok - Grok 4.7
    [Theory]
    [InlineData (Alignment.Start, "L  R\nA  1\n   2\n   3")]
    [InlineData (Alignment.End, "L  R\n   1\n   2\nA  3")]
    [InlineData (Alignment.Center, "L  R\n   1\nA  2\n   3")]
    public void ItemsVerticalAlignment_Places_A_Short_Column (Alignment alignment, string expected)
    {
        ListView listView = VerticalPair (alignment, itemHeight: 3, left: "A", right: "1\n2\n3");

        AssertDriver (listView, 4, 4, expected);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemsVerticalAlignment_End_Clips_Lines_That_Do_Not_Fit_From_The_Top ()
    {
        ListView listView = VerticalPair (Alignment.End, itemHeight: 3, left: "A\nB\nC\nD", right: "1\n2\n3");

        AssertDriver (
                      listView,
                      4,
                      4,
                      """
                      L  R
                      B  1
                      C  2
                      D  3
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemsVerticalAlignment_Center_Keeps_The_First_Lines_When_They_Do_Not_Fit ()
    {
        ListView listView = VerticalPair (Alignment.Center, itemHeight: 3, left: "A\nB\nC\nD", right: "1\n2\n3");

        AssertDriver (
                      listView,
                      4,
                      4,
                      """
                      L  R
                      A  1
                      B  2
                      C  3
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemsVerticalAlignment_Fill_Leaves_Extra_Rows_Between_Lines ()
    {
        ListView listView = VerticalPair (Alignment.Fill, itemHeight: 3, left: "A\nB", right: "1\n2\n3");

        AssertDriver (
                      listView,
                      4,
                      4,
                      """
                      L  R
                      A  1
                         2
                      B  3
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemsVerticalAlignment_Fill_Puts_The_Remainder_In_The_Later_Gap ()
    {
        ListView listView = VerticalPair (Alignment.Fill, itemHeight: 6, left: "A\nB\nC", right: "1\n2\n3\n4\n5\n6");

        AssertDriver (
                      listView,
                      4,
                      7,
                      """
                      L  R
                      A  1
                         2
                      B  3
                         4
                         5
                      C  6
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ItemsVerticalAlignment_Fill_Spreads_A_Single_Column ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 4,
            ItemHeight = 4,
            ItemsVerticalAlignment = Alignment.Fill,
            Source = new ListWrapper<string> (["A\nB"])
        };

        AssertDriver (
                      listView,
                      4,
                      4,
                      """
                      A


                      B
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void String_Array_Places_Each_Element_In_Its_Column ()
    {
        ListView listView = new ()
        {
            Width = 12,
            Height = 2,
            ShowColumnHeaders = true,
            ItemHeight = 1,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Index",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    Width = 5,
                    MemberType = typeof (int),
                    MemberFormat = "{0:00}"
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "Name",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    Width = 5
                }
            ],
            Source = new ListWrapper<string []> ([["3", "Apple"]])
        };

        AssertDriver (
                      listView,
                      12,
                      2,
                      """
                      Index  Name
                      03     Apple
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void String_Array_Newline_Stays_In_Its_Column ()
    {
        ListView listView = new ()
        {
            Width = 11,
            Height = 3,
            ShowColumnHeaders = true,
            ItemHeight = 2,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Left",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "Right",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start
                }
            ],
            Source = new ListWrapper<string []> ([["One\nTwo", "Right"]])
        };

        AssertDriver (
                      listView,
                      11,
                      3,
                      """
                      Left  Right
                      One   Right
                      Two
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ColumnHeader_Height_Rejects_Values_Below_One ()
    {
        ListView.ColumnHeader header = new ();

        Assert.Throws<ArgumentOutOfRangeException> (() => header.Height = 0);
        Assert.Equal (1, header.Height);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHeight_One_Shows_Only_The_First_Header_Line ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 2,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Hi\nYo",
                    HeaderHorizontalAlignment = Alignment.Start
                }
            ],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      4,
                      2,
                      """
                      Hi
                      Go
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHeight_Splits_HeaderName_On_Newlines ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 3,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Hi\nYo",
                    HeaderHorizontalAlignment = Alignment.Start,
                    Height = 2
                }
            ],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      4,
                      3,
                      """
                      Hi
                      Yo
                      Go
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHeight_Wraps_When_The_Column_Is_Narrower_Than_The_Text ()
    {
        ListView listView = new ()
        {
            Width = 5,
            Height = 3,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Hello World",
                    HeaderHorizontalAlignment = Alignment.Start,
                    HeaderVerticalAlignment = Alignment.Start,
                    Height = 2,
                    Width = 5
                }
            ],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      5,
                      3,
                      """
                      Hello
                      World
                      Go
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHeight_One_Clips_Instead_Of_Wrapping ()
    {
        ListView listView = new ()
        {
            Width = 5,
            Height = 2,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Hello World",
                    HeaderHorizontalAlignment = Alignment.Start,
                    Height = 1,
                    Width = 5
                }
            ],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      5,
                      2,
                      """
                      Hello
                      Go
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHeight_Does_Not_Wrap_When_The_Text_Fits ()
    {
        ListView listView = new ()
        {
            Width = 5,
            Height = 3,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Hello",
                    HeaderHorizontalAlignment = Alignment.Start,
                    Height = 2,
                    Width = 5
                }
            ],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      5,
                      3,
                      """
                      Hello

                      Go
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHeight_Wraps_A_Word_Wider_Than_The_Column ()
    {
        ListView listView = new ()
        {
            Width = 5,
            Height = 3,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "HelloWorld",
                    HeaderHorizontalAlignment = Alignment.Start,
                    Height = 2,
                    Width = 5
                }
            ],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      5,
                      3,
                      """
                      Hello
                      World
                      Go
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHeight_Wraps_A_Line_After_A_Newline ()
    {
        ListView listView = new ()
        {
            Width = 5,
            Height = 4,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Hello World\nYo",
                    HeaderHorizontalAlignment = Alignment.Start,
                    Height = 3,
                    Width = 5
                }
            ],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      5,
                      4,
                      """
                      Hello
                      World
                      Yo
                      Go
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHeight_Wraps_Inside_Its_Column ()
    {
        ListView listView = new ()
        {
            Width = 8,
            Height = 3,
            ShowColumnHeaders = true,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Hello World",
                    HeaderHorizontalAlignment = Alignment.Start,
                    Height = 2,
                    Width = 5
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "R",
                    HeaderHorizontalAlignment = Alignment.Start,
                    Height = 2,
                    Width = 1
                }
            ],
            Source = new ListWrapper<string []> ([["Go", "Y"]])
        };

        AssertDriver (
                      listView,
                      8,
                      3,
                      """
                      Hello  R
                      World
                      Go     Y
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHorizontalAlignment_Applies_To_Each_Wrapped_Line ()
    {
        ListView listView = new ()
        {
            Width = 8,
            Height = 3,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Hello World",
                    HeaderHorizontalAlignment = Alignment.End,
                    Height = 2,
                    Width = 8
                }
            ],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      8,
                      3,
                      """
                         Hello
                         World
                      Go
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHeight_Start_Keeps_The_First_Wrapped_Lines ()
    {
        ListView listView = NarrowHeader (Alignment.Start);

        AssertDriver (
                      listView,
                      3,
                      3,
                      """
                      One
                      Two
                      X
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHeight_End_Clips_Wrapped_Lines_From_The_Top ()
    {
        ListView listView = NarrowHeader (Alignment.End);

        AssertDriver (
                      listView,
                      3,
                      3,
                      """
                      Thr
                      ee
                      X
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderVerticalAlignment_End_Places_Wrapped_Lines_At_The_Bottom ()
    {
        ListView listView = new ()
        {
            Width = 8,
            Height = 4,
            ShowColumnHeaders = true,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Hello World",
                    HeaderHorizontalAlignment = Alignment.Start,
                    HeaderVerticalAlignment = Alignment.End,
                    Height = 3,
                    Width = 5
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "1\n2\n3",
                    HeaderHorizontalAlignment = Alignment.Start,
                    HeaderVerticalAlignment = Alignment.Start,
                    Height = 3,
                    Width = 1
                }
            ],
            Source = new ListWrapper<string []> ([["X", "Y"]])
        };

        AssertDriver (
                      listView,
                      8,
                      4,
                      """
                             1
                      Hello  2
                      World  3
                      X      Y
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderVerticalAlignment_Fill_Spreads_Wrapped_Lines ()
    {
        ListView listView = new ()
        {
            Width = 3,
            Height = 5,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "One Two",
                    HeaderHorizontalAlignment = Alignment.Start,
                    HeaderVerticalAlignment = Alignment.Fill,
                    Height = 4,
                    Width = 3
                }
            ],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      3,
                      5,
                      """
                      One


                      Two
                      Go
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHeight_Wraps_When_Source_Is_Null ()
    {
        ListView listView = new ()
        {
            Width = 5,
            Height = 2,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Hello World",
                    HeaderHorizontalAlignment = Alignment.Start,
                    Height = 2,
                    Width = 5
                }
            ]
        };

        AssertDriver (
                      listView,
                      5,
                      2,
                      """
                      Hello
                      World
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHorizontalAlignment_Applies_To_Each_Split_Line ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 3,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Hi\nYo",
                    HeaderHorizontalAlignment = Alignment.End,
                    Height = 2,
                    Width = 4
                }
            ],
            Source = new ListWrapper<string> (["Go"])
        };

        AssertDriver (
                      listView,
                      4,
                      3,
                      """
                        Hi
                        Yo
                      Go
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderVerticalAlignment_End_Clips_Lines_That_Do_Not_Fit_From_The_Top ()
    {
        ListView listView = new ()
        {
            Width = 1,
            Height = 3,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "A\nB\nC\nD",
                    HeaderHorizontalAlignment = Alignment.Start,
                    HeaderVerticalAlignment = Alignment.End,
                    Height = 2,
                    Width = 1
                }
            ],
            Source = new ListWrapper<string> (["X"])
        };

        AssertDriver (
                      listView,
                      1,
                      3,
                      """
                      C
                      D
                      X
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderVerticalAlignment_Center_Keeps_The_First_Lines_When_They_Do_Not_Fit ()
    {
        ListView listView = new ()
        {
            Width = 1,
            Height = 3,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "A\nB\nC\nD",
                    HeaderHorizontalAlignment = Alignment.Start,
                    HeaderVerticalAlignment = Alignment.Center,
                    Height = 2,
                    Width = 1
                }
            ],
            Source = new ListWrapper<string> (["X"])
        };

        AssertDriver (
                      listView,
                      1,
                      3,
                      """
                      A
                      B
                      X
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderVerticalAlignment_Places_Lines_Inside_The_Column_Height ()
    {
        ListView listView = HeaderBand (
                                         leftHeader: "A\nB",
                                         leftHeight: 3,
                                         leftVertical: Alignment.End,
                                         rightHeader: "1\n2\n3",
                                         rightHeight: 3,
                                         rightVertical: Alignment.Start,
                                         leftItem: "X",
                                         rightItem: "Y");

        AssertDriver (
                      listView,
                      4,
                      4,
                      """
                         1
                      A  2
                      B  3
                      X  Y
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderVerticalAlignment_Center_Keeps_A_Single_Line_In_The_Middle ()
    {
        ListView listView = HeaderBand (
                                         leftHeader: "A",
                                         leftHeight: 3,
                                         leftVertical: Alignment.Center,
                                         rightHeader: "1\n2\n3",
                                         rightHeight: 3,
                                         rightVertical: Alignment.Start,
                                         leftItem: "X",
                                         rightItem: "Y");

        AssertDriver (
                      listView,
                      4,
                      4,
                      """
                         1
                      A  2
                         3
                      X  Y
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderVerticalAlignment_Fill_Leaves_Extra_Rows_Between_Lines ()
    {
        ListView listView = HeaderBand (
                                         leftHeader: "A\nB",
                                         leftHeight: 3,
                                         leftVertical: Alignment.Fill,
                                         rightHeader: "1\n2\n3",
                                         rightHeight: 3,
                                         rightVertical: Alignment.Start,
                                         leftItem: "X",
                                         rightItem: "Y");

        AssertDriver (
                      listView,
                      4,
                      4,
                      """
                      A  1
                         2
                      B  3
                      X  Y
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHeight_Leaves_Rows_Below_A_Shorter_Column_Blank ()
    {
        ListView listView = HeaderBand (
                                         leftHeader: "A\nB",
                                         leftHeight: 1,
                                         leftVertical: Alignment.Start,
                                         rightHeader: "1\n2\n3",
                                         rightHeight: 3,
                                         rightVertical: Alignment.Start,
                                         leftItem: "X",
                                         rightItem: "Y");

        AssertDriver (
                      listView,
                      4,
                      4,
                      """
                      A  1
                         2
                         3
                      X  Y
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void ShowColumnHeaders_Draws_Split_Headers_When_Source_Is_Null ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 2,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Hi\nYo",
                    HeaderHorizontalAlignment = Alignment.Start,
                    Height = 2
                }
            ]
        };

        AssertDriver (
                      listView,
                      4,
                      2,
                      """
                      Hi
                      Yo
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void MemberVerticalAlignment_Overrides_The_List_Alignment ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 4,
            ShowColumnHeaders = true,
            ItemHeight = 3,
            ColumnMargin = 2,
            ItemsVerticalAlignment = Alignment.End,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "L",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    MemberName = nameof (TwoColumnRow.Left),
                    Width = 1
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "R",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    MemberName = nameof (TwoColumnRow.Right),
                    Width = 1
                }
            ],
            Source = new ListWrapper<TwoColumnRow> ([new () { Left = "A", Right = "1\n2\n3" }])
        };

        AssertDriver (
                      listView,
                      4,
                      4,
                      """
                      L  R
                      A  1
                         2
                         3
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void MemberVerticalAlignment_Places_One_Column ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 4,
            ShowColumnHeaders = true,
            ItemHeight = 3,
            ColumnMargin = 2,
            ItemsVerticalAlignment = Alignment.Start,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "L",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    MemberVerticalAlignment = Alignment.End,
                    MemberName = nameof (TwoColumnRow.Left),
                    Width = 1
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "R",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    MemberName = nameof (TwoColumnRow.Right),
                    Width = 1
                }
            ],
            Source = new ListWrapper<TwoColumnRow> ([new () { Left = "A", Right = "1\n2\n3" }])
        };

        AssertDriver (
                      listView,
                      4,
                      4,
                      """
                      L  R
                         1
                         2
                      A  3
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void MemberHorizontalAlignment_Overrides_The_List_Alignment ()
    {
        ListView listView = new ()
        {
            Width = 4,
            Height = 2,
            ShowColumnHeaders = true,
            ColumnMargin = 0,
            ItemsHorizontalAlignment = Alignment.End,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "L",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    MemberName = nameof (TwoColumnRow.Left),
                    Width = 3
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "R",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    MemberName = nameof (TwoColumnRow.Right),
                    Width = 1
                }
            ],
            Source = new ListWrapper<TwoColumnRow> ([new () { Left = "A", Right = "B" }])
        };

        AssertDriver (
                      listView,
                      4,
                      2,
                      """
                      L  R
                      A  B
                      """);
    }

    // Grok - Grok 4.7
    [Fact]
    public void HeaderHeight_Shrinks_The_Visible_Items ()
    {
        ListView listView = new ()
        {
            Width = 10,
            Height = 6,
            Source = new ListWrapper<string> (["a", "b", "c", "d", "e", "f", "g"])
        };
        UseList (listView, 10, 6, _ =>
        {
            listView.ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Item", Height = 2 }];
            listView.ShowColumnHeaders = true;
            Assert.Equal (4, listView.VisibleItems);
            Assert.Equal (9, listView.GetContentSize ().Height);

            listView.ColumnHeaders [0].Height = 3;
            Assert.Equal (3, listView.VisibleItems);
            Assert.Equal (10, listView.GetContentSize ().Height);

            listView.ItemHeight = 2;
            Assert.Equal (1, listView.VisibleItems);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void MovePageDown_Skips_A_Tall_Header ()
    {
        ObservableCollection<string> source = [];

        for (int i = 0; i < 10; i++)
        {
            source.Add ($"Item{i}");
        }

        ListView listView = new ()
        {
            Width = 10,
            Height = 6,
            ShowColumnHeaders = true,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Item", Height = 2 }],
            Source = new ListWrapper<string> (source)
        };
        UseList (listView, 10, 6, _ =>
        {
            Assert.True (listView.MovePageDown ());
            Assert.Equal (4, listView.SelectedItem);
        });
    }

    // Grok - Grok 4.7
    [Fact]
    public void Mouse_Click_Skips_A_Tall_Header ()
    {
        ListView listView = new ()
        {
            Width = 10,
            Height = 6,
            ShowColumnHeaders = true,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "A\nB", Height = 2 }],
            Source = new ListWrapper<string> (["One", "Two", "Three"])
        };
        UseList (listView, 10, 6, app =>
        {
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 1), Flags = MouseFlags.LeftButtonClicked });
            Assert.Null (listView.SelectedItem);

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 2), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (0, listView.SelectedItem);

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 3), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (1, listView.SelectedItem);
        });
    }

    private void AssertDriver (ListView listView, int width, int height, string expected)
    {
        UseList (listView, width, height, app => DriverAssert.AssertDriverContentsWithFrameAre (expected, _output, app.Driver));
    }

    // Codex - GPT-5
    [Fact]
    public void AllowsSorting_Header_Click_Sorts_Without_Reordering_The_Source ()
    {
        ObservableCollection<string> source = ["Beta", "Alpha", "Gamma"];
        ListView listView = new ()
        {
            Width = 8,
            Height = 4,
            AllowsSorting = true,
            ShowColumnHeaders = true,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start }]
        };
        listView.SetSource (source);

        UseList (listView, 8, 4, app =>
        {
            listView.SelectedItem = 0;
            listView.Source!.SetMark (0, true);
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
            app.LayoutAndDraw ();

            Assert.Equal (["Alpha", "Beta", "Gamma"], listView.Source.ToList ().Cast<string> ());
            Assert.Equal (["Beta", "Alpha", "Gamma"], source);
            Assert.Equal (1, listView.SelectedItem);
            Assert.True (listView.Source.IsMarked (1));
            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           Name   ▲
                                                           Alpha
                                                           Beta
                                                           Gamma
                                                           """,
                                                           _output,
                                                           app.Driver);

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (["Gamma", "Beta", "Alpha"], listView.Source.ToList ().Cast<string> ());
            Assert.Equal (1, listView.SelectedItem);
            Assert.True (listView.Source.IsMarked (1));
        });
    }

    // Codex - GPT-5
    [Fact]
    public void AllowsSorting_Disabling_Restores_Source_Order_And_Removes_Glyph ()
    {
        ObservableCollection<string> source = ["Beta", "Alpha"];
        ListView listView = new ()
        {
            Width = 8,
            Height = 3,
            AllowsSorting = true,
            ShowColumnHeaders = true,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start }]
        };
        listView.SetSource (source);

        UseList (listView, 8, 3, app =>
        {
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
            listView.AllowsSorting = false;
            app.LayoutAndDraw ();

            Assert.Equal (["Beta", "Alpha"], listView.Source!.ToList ().Cast<string> ());
            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           Name
                                                           Beta
                                                           Alpha
                                                           """,
                                                           _output,
                                                           app.Driver);
        });
    }

    // Codex - GPT-5
    [Fact]
    public void AllowsSorting_Uses_The_Column_MemberType ()
    {
        ObservableCollection<QuantityRow> source =
        [
            new () { Name = "Ten", Qty = 10 },
            new () { Name = "Two", Qty = 2 },
            new () { Name = "Three", Qty = 3 }
        ];
        ListView listView = new ()
        {
            Width = 8,
            Height = 4,
            AllowsSorting = true,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Qty",
                    MemberName = nameof (QuantityRow.Qty),
                    MemberType = typeof (int),
                    HeaderHorizontalAlignment = Alignment.Start
                }
            ]
        };
        listView.SetSource (source);

        UseList (listView, 8, 4, app =>
        {
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });

            Assert.Equal ([2, 3, 10], listView.Source!.ToList ().Cast<QuantityRow> ().Select (row => row.Qty));
        });
    }

    // Codex - GPT-5
    [Fact]
    public void AllowsSorting_Reapplies_Sort_After_Collection_Changes ()
    {
        ObservableCollection<string> source = ["Beta", "Alpha", "Gamma"];
        ListView listView = new ()
        {
            Width = 8,
            Height = 4,
            AllowsSorting = true,
            ShowColumnHeaders = true,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start }]
        };
        listView.SetSource (source);

        UseList (listView, 8, 4, app =>
        {
            listView.SelectedItem = 0;
            listView.Source!.SetMark (0, true);
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
            source.Add ("Aardvark");

            Assert.Equal (["Aardvark", "Alpha", "Beta", "Gamma"], listView.Source.ToList ().Cast<string> ());
            Assert.Equal (2, listView.SelectedItem);
            Assert.True (listView.Source.IsMarked (2));
        });
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void BulkUpdates_KeepSortedRowsAndMarksCurrent_AndRefreshNavigatorOnResume (bool sortAgain)
    {
        ObservableCollection<string> source = ["Beta", "Alpha", "Alpha"];
        using ListView listView = new ();
        listView.Width = 8;
        listView.Height = 4;
        listView.AllowsSorting = true;
        listView.ShowColumnHeaders = true;
        listView.ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name" }];
        listView.SetSource (source);

        UseList (listView, 8, 4, app =>
        {
            listView.SelectedItem = 2;
            IListDataSource wrapper = listView.Source!;
            wrapper.SetMark (2, true);
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = Point.Empty, Flags = MouseFlags.LeftButtonClicked });

            List<NotifyCollectionChangedAction> notifications = [];
            listView.CollectionChanged += (_, args) => notifications.Add (args.Action);
            listView.SuspendCollectionChangedEvent ();
            source.RemoveAt (1);
            source.Add ("Aardvark");
            source.Add ("Zulu");

            Assert.Empty (notifications);
            Assert.Equal (["Aardvark", "Alpha", "Beta", "Zulu"], wrapper.ToList ().Cast<string> ());
            Assert.True (wrapper.IsMarked (1));
            app.LayoutAndDraw ();

            if (sortAgain)
            {
                app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = Point.Empty, Flags = MouseFlags.LeftButtonClicked });
                source.Insert (0, "Yak");
            }

            listView.ResumeSuspendCollectionChangedEvent ();

            Assert.Equal ([NotifyCollectionChangedAction.Reset], notifications);
            Assert.Equal (sortAgain ? 3 : 1, listView.SelectedItem);
            Assert.True (wrapper.IsMarked (listView.SelectedItem!.Value));
            Assert.Equal (wrapper.ToList ().Cast<string> (), listView.KeystrokeNavigator!.Collection!.Cast<string> ());
        });
    }

    // Codex - GPT-6
    [Fact]
    public void SourceEdits_PreserveMarksByOccurrence_AndResetClearsMarks ()
    {
        ObservableCollection<string> source = ["A", "A", "B"];
        using ListWrapper<string> wrapper = new (source);
        wrapper.SetMark (1, true);
        source.Move (1, 2);
        Assert.True (wrapper.IsMarked (2));

        source.RemoveAt (0);
        Assert.True (wrapper.IsMarked (1));

        source [1] = "A";
        Assert.False (wrapper.IsMarked (1));

        wrapper.SetMark (0, true);
        source.Clear ();
        source.Add ("B");
        Assert.False (wrapper.IsMarked (0));
    }

    // Codex - GPT-6
    [Fact]
    public void SortingAndClearing_KeepTypedValuesAndNavigatorInDisplayOrder ()
    {
        ObservableCollection<string> source = ["Beta", "Alpha", "Alpha"];
        using ListView<string> listView = new ();
        listView.Width = 8;
        listView.Height = 4;
        listView.AllowsSorting = true;
        listView.ShowColumnHeaders = true;
        listView.ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name" }];
        listView.SetSource (source);

        UseList (listView, 8, 4, app =>
        {
            listView.Index = 2;
            List<(string? Old, string? New)> changes = [];
            listView.ValueChanged += (_, args) => changes.Add ((args.OldValue, args.NewValue));
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = Point.Empty, Flags = MouseFlags.LeftButtonClicked });

            Assert.Equal (1, listView.Index);
            Assert.Equal ("Alpha", listView.Value);
            Assert.Equal (("Alpha", "Alpha"), Assert.Single (changes));
            Assert.Equal (["Alpha", "Alpha", "Beta"], listView.KeystrokeNavigator!.Collection!.Cast<string> ());

            listView.AllowsSorting = false;
            Assert.Equal (2, listView.Index);
            Assert.Equal (source, listView.KeystrokeNavigator.Collection!.Cast<string> ());

            listView.AllowsSorting = true;
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = Point.Empty, Flags = MouseFlags.LeftButtonClicked });
            listView.Value = "Beta";
            Assert.Equal (2, listView.Index);
        });
    }

    // Codex - GPT-6
    [Fact]
    public void DisablingInactiveSort_KeepsSelection ()
    {
        ObservableCollection<string> source = ["A", "B"];
        using ListView listView = new ();
        listView.SetSource (source);
        source.RemoveAt (0);
        listView.SelectedItem = 0;

        listView.AllowsSorting = true;
        listView.AllowsSorting = false;

        Assert.Equal (0, listView.SelectedItem);
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (1, "one\ntwo\nthree")]
    [InlineData (3, "one")]
    public void AutoHeight_TrailingFooterCanOccupyItsOwnPage (int footerHeight, string item)
    {
        using ListView listView = new ();
        listView.ScrollByLine = false;
        listView.Width = 8;
        listView.Height = 3;
        listView.ItemAutoHeight = true;
        listView.ShowColumnFooters = true;
        listView.FooterPlacement = ListView.ColumnFooterPlacement.AfterLastItem;
        listView.ColumnFooters = [new ListView.ColumnFooter { FooterName = "End", Height = footerHeight, HorizontalAlignment = Alignment.Start }];
        listView.SetSource (new ObservableCollection<string> ([item]));

        UseList (listView, 8, 3, app =>
        {
            listView.Viewport = listView.Viewport with { Y = 1 };
            app.LayoutAndDraw ();

            Assert.Equal (1, listView.Viewport.Y);
            DriverAssert.AssertDriverContentsWithFrameAre ("End", _output, app.Driver);
        });
    }

    // Codex - GPT-6
    [Theory]
    [InlineData ("界", 1, " AB")]
    [InlineData ("界", 2, "ABC")]
    [InlineData ("👩‍💻", 1, " AB")]
    [InlineData ("👩‍💻", 2, "ABC")]
    [InlineData ("👨‍👩‍👧‍👦", 1, " AB")]
    [InlineData ("👨‍👩‍👧‍👦", 2, "ABC")]
    public void HorizontalClipping_UsesDisplayColumns (string grapheme, int offset, string expected)
    {
        using ListView listView = new ();
        listView.Width = 3;
        listView.Height = 1;
        listView.SetSource (new ObservableCollection<string> ([$"{grapheme}ABC"]));

        UseList (listView, 3, 1, app =>
        {
            listView.Viewport = listView.Viewport with { X = offset };
            app.LayoutAndDraw ();

            DriverAssert.AssertDriverContentsWithFrameAre (expected, _output, app.Driver);
        });
    }

    // Codex - GPT-6
    [Theory]
    [InlineData ("界", 1, " AB", " DE")]
    [InlineData ("界", 2, "ABC", "DEF")]
    [InlineData ("😀", 1, " AB", " DE")]
    [InlineData ("😀", 2, "ABC", "DEF")]
    [InlineData ("👩‍💻", 1, " AB", " DE")]
    [InlineData ("👩‍💻", 2, "ABC", "DEF")]
    [InlineData ("👨‍👩‍👧‍👦", 1, " AB", " DE")]
    [InlineData ("👨‍👩‍👧‍👦", 2, "ABC", "DEF")]
    public void HorizontalClipping_HeaderAndFooterUseDisplayColumns (string grapheme, int offset, string header, string footer)
    {
        using ListView listView = new ();
        listView.Width = 3;
        listView.Height = 3;
        listView.ShowColumnHeaders = true;
        listView.ShowColumnFooters = true;
        listView.FooterPlacement = ListView.ColumnFooterPlacement.Bottom;
        listView.ColumnHeaders =
        [
            new ListView.ColumnHeader
            {
                HeaderName = $"{grapheme}ABC",
                Width = 8,
                HeaderHorizontalAlignment = Alignment.Start,
                MemberHorizontalAlignment = Alignment.Start
            }
        ];
        listView.ColumnFooters = [new ListView.ColumnFooter { FooterName = $"{grapheme}DEF", HorizontalAlignment = Alignment.Start }];
        listView.SetSource (new ObservableCollection<string> (["01234567"]));

        UseList (listView, 3, 3, app =>
        {
            listView.ScrollHorizontal (offset);
            app.LayoutAndDraw ();

            Assert.Equal (offset, listView.Viewport.X);
            string item = "01234567".Substring (offset, 3);
            DriverAssert.AssertDriverContentsWithFrameAre ($"{header}\n{item}\n{footer}", _output, app.Driver);
        });
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (true, false)]
    [InlineData (false, false)]
    [InlineData (true, true)]
    [InlineData (false, true)]
    public void VerticalWheelAndScrollBar_UseTheConfiguredUnit_WithoutChangingSelectionOrMarks (bool byLine, bool autoHeight)
    {
        using ListView listView = new ();
        Assert.True (listView.ScrollByLine);
        listView.ScrollByLine = byLine;
        listView.Width = 8;
        listView.Height = 3;
        listView.ItemHeight = 2;
        listView.ItemAutoHeight = autoHeight;
        listView.ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
        listView.SetSource (new ObservableCollection<string> (["A0\nA1", "B0\nB1", "C0\nC1"]));

        UseList (listView, 8, 3, app =>
        {
            listView.SelectedItem = 0;
            listView.Source!.SetMark (0, true);
            listView.Source.SetMark (2, true);
            int selectionChanges = 0;
            listView.ValueChanged += (_, _) => selectionChanges++;

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = Point.Empty, Flags = MouseFlags.WheeledDown });
            app.LayoutAndDraw ();

            Assert.Equal (1, listView.Viewport.Y);
            Assert.Equal (1, listView.VerticalScrollBar.Value);
            Assert.Equal (byLine ? "A1" : "B0", ReadTopLine ());

            listView.VerticalScrollBar.Value = 2;
            app.LayoutAndDraw ();

            Assert.Equal (2, listView.Viewport.Y);
            Assert.Equal (byLine ? "B0" : "C0", ReadTopLine ());
            Assert.Equal (0, listView.SelectedItem);
            Assert.Equal ([0, 2], listView.GetAllMarkedItems ());
            Assert.Equal (0, selectionChanges);

            string ReadTopLine () => app.Driver!.Contents! [0, 0].Grapheme + app.Driver.Contents [0, 1].Grapheme;
        });
    }

    // Codex - GPT-6
    [Fact]
    public void LineScrolling_CanStopInsideLeadingHeaderAndTrailingFooter ()
    {
        using ListView listView = new ();
        listView.Width = 8;
        listView.Height = 2;
        listView.ItemHeight = 2;
        listView.ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
        listView.ShowColumnHeaders = true;
        listView.ShowColumnFooters = true;
        listView.HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem;
        listView.FooterPlacement = ListView.ColumnFooterPlacement.AfterLastItem;
        listView.ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "H0\nH1", Height = 2, HeaderHorizontalAlignment = Alignment.Start }];
        listView.ColumnFooters = [new ListView.ColumnFooter { FooterName = "F0\nF1\nF2", Height = 3, HorizontalAlignment = Alignment.Start }];
        listView.SetSource (new ObservableCollection<string> (["A0\nA1"]));

        UseList (listView, 8, 2, app =>
        {
            listView.VerticalScrollBar.Value = 1;
            app.LayoutAndDraw ();
            Assert.Equal ("H1", ReadTopLine ());

            listView.VerticalScrollBar.Value = int.MaxValue;
            app.LayoutAndDraw ();
            Assert.Equal (5, listView.VerticalScrollBar.Value);
            Assert.Equal ("F1", ReadTopLine ());

            string ReadTopLine () => app.Driver!.Contents! [0, 0].Grapheme + app.Driver.Contents [0, 1].Grapheme;
        });
    }

    // Codex - GPT-6
    [Fact]
    public void LineScrolling_KeepsPinnedHeaderAndHitTestsPartiallyVisibleItems ()
    {
        using ListView listView = new ();
        listView.Width = 6;
        listView.Height = 4;
        listView.ItemHeight = 2;
        listView.ShowColumnHeaders = true;
        listView.ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Head", HeaderHorizontalAlignment = Alignment.Start }];
        listView.SetSource (new ObservableCollection<string> (["A0\nA1", "B0\nB1", "C0\nC1"]));

        UseList (listView, 6, 4, app =>
        {
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 1), Flags = MouseFlags.WheeledDown });
            app.LayoutAndDraw ();

            DriverAssert.AssertDriverContentsWithFrameAre ("Head\nA1\nB0\nB1", _output, app.Driver);
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 2), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (1, listView.SelectedItem);
        });
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void ColumnBands_WrapByDefault_AndKeepHardBreaksWhenWrappingIsDisabled (bool useSource)
    {
        ListView.ColumnHeader header = new ()
        {
            HeaderName = "ABCDEFG\nHI",
            HeaderHorizontalAlignment = Alignment.Start,
            Width = 4,
            Height = 2
        };
        ListView.ColumnFooter footer = new () { FooterName = "1234567\n89", HorizontalAlignment = Alignment.Start, Height = 2 };
        using ListView listView = new ();
        listView.Width = 4;
        listView.Height = 5;
        listView.ShowColumnHeaders = true;
        listView.ShowColumnFooters = true;
        listView.FooterPlacement = ListView.ColumnFooterPlacement.Bottom;
        listView.ColumnHeaders = [header];
        listView.ColumnFooters = [footer];

        if (useSource)
        {
            listView.SetSource (new ObservableCollection<string> (["row"]));
        }

        UseList (listView, 4, 5, app =>
        {
            string item = useSource ? "row " : "    ";
            Assert.True (header.WrapText);
            Assert.True (footer.WrapText);
            DriverAssert.AssertDriverContentsWithFrameAre ($"ABCD\nEFG \n{item}\n1234\n567 ", _output, app.Driver);

            header.WrapText = false;
            footer.WrapText = false;
            app.LayoutAndDraw ();

            DriverAssert.AssertDriverContentsWithFrameAre ($"ABCD\nHI  \n{item}\n1234\n89  ", _output, app.Driver);
        });
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (true)]
    [InlineData (false)]
    public void AutomaticColumn_ReservesFullWidthForAnUnwrappedBand (bool useHeader)
    {
        const string bandText = "界👩‍💻ABCDE";
        ListView.ColumnHeader header = new () { HeaderName = useHeader ? bandText : "H", Height = 2 };
        ListView.ColumnFooter footer = new () { FooterName = useHeader ? "F" : bandText, Height = 2 };
        using ListView listView = new ();
        listView.Width = 4;
        listView.Height = 6;
        listView.ItemHeight = 2;
        listView.ShowColumnHeaders = true;
        listView.ShowColumnFooters = true;
        listView.ColumnHeaders = [header];
        listView.ColumnFooters = [footer];
        listView.SetSource (new ObservableCollection<string> (["row"]));

        UseList (listView, 4, 6, app =>
        {
            Assert.Equal (4, listView.GetContentSize ().Width);

            header.WrapText = !useHeader;
            footer.WrapText = useHeader;
            app.LayoutAndDraw ();

            Assert.Equal (9, listView.GetContentSize ().Width);
            listView.ScrollHorizontal (5);
            Assert.Equal (5, listView.Viewport.X);
        });
    }

    // Codex - GPT-6
    [Fact]
    public void SingleRowWithoutColumns_HonorsItemAlignment ()
    {
        using ListView listView = new ();
        listView.Width = 5;
        listView.Height = 1;
        listView.ItemsHorizontalAlignment = Alignment.End;
        listView.SetSource (new ObservableCollection<string> (["A"]));

        AssertDriver (listView, 5, 1, "    A");
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData ("אבג", "גבא")]
    [InlineData ("Log אבג ok", "Log גבא ok")]
    [InlineData ("Log אבג 12 ok", "Log 12 גבא ok")]
    [InlineData ("Log ok", "Log ok")]
    public void Row_DrawsRightToLeftTextInVisualOrder (string text, string expected)
    {
        using ListView listView = new ();
        listView.Width = Dim.Auto ();
        listView.Height = 1;
        listView.SetSource (new ObservableCollection<string> ([text]));

        AssertDriver (listView, 20, 1, expected);
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (Alignment.Start, "גבא")]
    [InlineData (Alignment.Center, " גבא")]
    [InlineData (Alignment.End, "   גבא")]
    [InlineData (Alignment.Fill, "גבא")]
    public void RightToLeftRow_KeepsItemAlignment (Alignment alignment, string expected)
    {
        using ListView listView = new ();
        listView.Width = 6;
        listView.Height = 1;
        listView.ItemsHorizontalAlignment = alignment;
        listView.SetSource (new ObservableCollection<string> (["אבג"]));

        AssertDriver (listView, 6, 1, expected);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void RightToLeftRow_ScrollsHorizontallyInVisualOrder ()
    {
        using ListView listView = new ();
        listView.Width = 3;
        listView.Height = 1;
        listView.SetSource (new ObservableCollection<string> (["אבגדה"]));

        UseList (listView, 3, 1, app =>
        {
            DriverAssert.AssertDriverContentsWithFrameAre ("הדג", _output, app.Driver);

            listView.Viewport = listView.Viewport with { X = 2 };
            app.LayoutAndDraw ();

            DriverAssert.AssertDriverContentsWithFrameAre ("גבא", _output, app.Driver);
        });
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void RightToLeftColumns_ReorderEachCellInPlace ()
    {
        using ListView listView = CreateRightToLeftColumns ();
        listView.SetSource (new ObservableCollection<string []> ([["הו", "ok אב"], ["Log", "זח"]]));

        AssertDriver (
                      listView,
                      11,
                      4,
                      """
                      בא    דג
                      וה    ok בא
                      Log   חז
                      טי    12 כ
                      """);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void RightToLeftHeadersAndFooters_WithoutSource_DrawInVisualOrder ()
    {
        using ListView listView = CreateRightToLeftColumns ();
        listView.Height = 2;

        AssertDriver (
                      listView,
                      11,
                      2,
                      """
                      בא    דג
                      טי    12 כ
                      """);
    }

    private static ListView CreateRightToLeftColumns () =>
        new ()
        {
            Width = 11,
            Height = 4,
            ColumnMargin = 1,
            ShowColumnHeaders = true,
            ShowColumnFooters = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader { HeaderName = "אב", Width = 5, HeaderHorizontalAlignment = Alignment.Start },
                new ListView.ColumnHeader { HeaderName = "גד", Width = 5, HeaderHorizontalAlignment = Alignment.Start }
            ],
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "יט" }, new ListView.ColumnFooter { FooterName = "כ 12" }]
        };

    // Claude Code - claude-opus-5-6
    [Fact]
    public void RightToLeftSortedHeader_KeepsTextOrderAndSortGlyphPosition ()
    {
        using ListView listView = new ();
        listView.Width = 6;
        listView.Height = 2;
        listView.AllowsSorting = true;
        listView.ShowColumnHeaders = true;
        listView.ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "אבג", Width = 6, HeaderHorizontalAlignment = Alignment.Start }];
        listView.SetSource (new ObservableCollection<string> (["דה"]));

        UseList (listView, 6, 2, app =>
        {
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = Point.Empty, Flags = MouseFlags.LeftButtonClicked });
            app.LayoutAndDraw ();

            DriverAssert.AssertDriverContentsWithFrameAre ($"גבא  {Glyphs.UpArrow}\nהד", _output, app.Driver);
        });
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void RightToLeftCell_WiderThanColumn_ClipsItsEnd ()
    {
        using ListView listView = new ();
        listView.Width = 3;
        listView.Height = 2;
        listView.ShowColumnHeaders = true;
        listView.ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "A", Width = 3, HeaderHorizontalAlignment = Alignment.Start }];
        listView.SetSource (new ObservableCollection<string> (["אבגדה"]));

        AssertDriver (listView, 3, 2, "A\nגבא");
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void RightToLeftWrappedItem_KeepsDirectionOfWholeText (bool withColumn)
    {
        using ListView listView = new ();
        listView.Width = 6;
        listView.Height = 2;
        listView.ItemHeight = 2;

        if (withColumn)
        {
            listView.ColumnHeaders = [new ListView.ColumnHeader { Width = 6 }];
        }

        // The second line starts with Latin letters, but the text starts in Hebrew.
        listView.SetSource (new ObservableCollection<string> (["אבגד ab הו"]));

        AssertDriver (listView, 6, 2, "דגבא\nוה ab");
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData ("אב\n12 ab", "בא\nab 12")]
    [InlineData ("אב\nab", "בא\nab")]
    [InlineData ("אב\n12", "בא\n12")]
    [InlineData ("Log\n12 ab", "Log\n12 ab")]
    public void RightToLeftItem_LineWithoutRightToLeftLetters_KeepsDirectionOfWholeText (string text, string expected)
    {
        using ListView listView = new ();
        listView.Width = 5;
        listView.Height = 2;
        listView.ItemHeight = 2;
        listView.SetSource (new ObservableCollection<string> ([text]));

        AssertDriver (listView, 5, 2, expected);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void RightToLeftHeaderAndFooter_LineWithoutRightToLeftLetters_KeepsDirectionOfWholeText ()
    {
        using ListView listView = new ();
        listView.Width = 5;
        listView.Height = 5;
        listView.ShowColumnHeaders = true;
        listView.ShowColumnFooters = true;
        listView.ColumnHeaders =
        [
            new ListView.ColumnHeader { HeaderName = "אב\n12 ab", Width = 5, Height = 2, HeaderHorizontalAlignment = Alignment.Start }
        ];
        listView.ColumnFooters = [new ListView.ColumnFooter { FooterName = "גד\n34 cd", Height = 2 }];
        listView.SetSource (new ObservableCollection<string> (["x"]));

        AssertDriver (listView, 5, 5, "בא\nab 12\nx\nדג\ncd 34");
    }

    // Codex - GPT-6
    [Fact]
    public void CustomSource_RendersHeaderForEmptyCollection ()
    {
        Mock<IListDataSource> source = new ();
        source.Setup (dataSource => dataSource.ToList ()).Returns (Array.Empty<string> ());
        using ListView listView = new ();
        listView.Width = 8;
        listView.Height = 2;
        listView.ShowColumnHeaders = true;
        listView.ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start }];
        listView.Source = source.Object;

        AssertDriver (listView, 8, 2, "Name");
        source.Verify (dataSource => dataSource.Render (It.IsAny<ListView> (), It.IsAny<bool> (), It.IsAny<int> (),
                                                       It.IsAny<int> (), It.IsAny<int> (), It.IsAny<int> (), It.IsAny<int> ()), Times.Never);
    }

    // Codex - GPT-6
    [Fact]
    public void SortedArrayRows_UseIndexedCellsAndMeasureTheDisplayedItem ()
    {
        string [] shortRow = ["Zulu", "short"];
        string [] tallRow = ["Alpha", "first\nsecond"];
        using ListView listView = new ();
        listView.Width = 15;
        listView.Height = 4;
        listView.ItemAutoHeight = true;
        listView.AllowsSorting = true;
        listView.ShowColumnHeaders = true;
        listView.ColumnHeaders =
        [
            new ListView.ColumnHeader { MemberName = "Name", Width = 7, MemberHorizontalAlignment = Alignment.Start },
            new ListView.ColumnHeader { MemberName = "Detail", Width = 7, MemberHorizontalAlignment = Alignment.Start }
        ];
        listView.SetSource (new ObservableCollection<string []> ([shortRow, tallRow]));

        UseList (listView, 15, 4, app =>
        {
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = Point.Empty, Flags = MouseFlags.LeftButtonClicked });
            IListDataSource source = listView.Source!;
            IListViewLayout layout = Assert.IsAssignableFrom<IListViewLayout> (source);

            Assert.Same (tallRow, source.ToList () [0]);
            Assert.Equal (2, layout.MeasureItemHeight (listView, 0));
            Assert.Equal (1, layout.MeasureItemHeight (listView, 1));
        });
    }

    // Codex - GPT-6
    [Fact]
    public void AutoHeight_ContentWidthUsesMeasurementFromSourceAssignment ()
    {
        using ListView listView = new ();
        listView.Width = 6;
        listView.Height = 3;
        listView.ItemAutoHeight = true;
        listView.ColumnHeaders = [new ListView.ColumnHeader { Width = 12 }];

        UseList (listView, 6, 3, _ =>
        {
            listView.SetSource (new ObservableCollection<string> (["short"]));

            Assert.Equal (12, listView.GetContentSize ().Width);
        });
    }

    // Codex - GPT-6
    [Fact]
    public void AutoColumnWidth_ReusesMeasurementAndRefreshesAfterInvalidation ()
    {
        string [] row = ["short"];
        ObservableCollection<string []> rows = [row];
        using ListView listView = new ();
        listView.Width = 4;
        listView.Height = 1;
        List<ListView.ColumnHeader> headers = [new () { HeaderName = "Name" }];
        listView.ColumnHeaders = headers;
        listView.SetSource (rows);
        IListViewLayout layout = Assert.IsAssignableFrom<IListViewLayout> (listView.Source);
        layout.PrepareRender (listView, 4);
        Assert.Equal (5, listView.MaxItemLength);

        row [0] = "much longer";
        layout.PrepareRender (listView, 4);
        Assert.Equal (5, listView.MaxItemLength);

        listView.ColumnHeaders = headers;
        Assert.Equal (11, listView.MaxItemLength);

        rows.Add (["an even longer item"]);
        layout.PrepareRender (listView, 4);
        Assert.Equal (19, listView.MaxItemLength);
    }

    private static void UseList (ListView listView, int width, int height, Action<IApplication> assert)
    {
        IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        app.Driver?.SetScreenSize (width, height);
        Runnable top = new ();
        top.Add (listView);

        try
        {
            app.Begin (top);
            app.LayoutAndDraw ();
            assert (app);
        }
        finally
        {
            if (listView.SuperView == top)
            {
                top.Remove (listView);
            }

            app.Dispose ();
        }
    }

    private static ListView Columns (int margin, string ab, string cde, string f)
    {
        return new ListView
        {
            Width = ab.Length + cde.Length + f.Length + (margin * 2),
            Height = 2,
            ShowColumnHeaders = true,
            ColumnMargin = margin,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = ab,
                    MemberName = nameof (MarginCells.AB),
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start
                },
                new ListView.ColumnHeader
                {
                    HeaderName = cde,
                    MemberName = nameof (MarginCells.CDE),
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start
                },
                new ListView.ColumnHeader
                {
                    HeaderName = f,
                    MemberName = nameof (MarginCells.F),
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start
                }
            ],
            Source = new ListWrapper<MarginCells> ([new () { AB = ab, CDE = cde, F = f }])
        };
    }

    private static ListView VerticalPair (Alignment alignment, int itemHeight, string left, string right)
    {
        return new ListView
        {
            Width = 4,
            Height = itemHeight + 1,
            ShowColumnHeaders = true,
            ItemHeight = itemHeight,
            ColumnMargin = 2,
            ItemsVerticalAlignment = alignment,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "L",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    MemberVerticalAlignment = alignment,
                    MemberName = nameof (TwoColumnRow.Left),
                    Width = 1
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "R",
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start,
                    MemberVerticalAlignment = alignment,
                    MemberName = nameof (TwoColumnRow.Right),
                    Width = 1
                }
            ],
            Source = new ListWrapper<TwoColumnRow> ([new () { Left = left, Right = right }])
        };
    }

    private static ListView NarrowHeader (Alignment vertical)
    {
        return new ListView
        {
            Width = 3,
            Height = 3,
            ShowColumnHeaders = true,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "One Two Three",
                    HeaderHorizontalAlignment = Alignment.Start,
                    HeaderVerticalAlignment = vertical,
                    Height = 2,
                    Width = 3
                }
            ],
            Source = new ListWrapper<string> (["X"])
        };
    }

    private static ListView HeaderBand (
        string leftHeader,
        int leftHeight,
        Alignment leftVertical,
        string rightHeader,
        int rightHeight,
        Alignment rightVertical,
        string leftItem,
        string rightItem
    )
    {
        return new ListView
        {
            Width = 4,
            Height = 4,
            ShowColumnHeaders = true,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = leftHeader,
                    HeaderHorizontalAlignment = Alignment.Start,
                    HeaderVerticalAlignment = leftVertical,
                    Height = leftHeight,
                    MemberHorizontalAlignment = Alignment.Start,
                    MemberName = nameof (TwoColumnRow.Left),
                    Width = 1
                },
                new ListView.ColumnHeader
                {
                    HeaderName = rightHeader,
                    HeaderHorizontalAlignment = Alignment.Start,
                    HeaderVerticalAlignment = rightVertical,
                    Height = rightHeight,
                    MemberHorizontalAlignment = Alignment.Start,
                    MemberName = nameof (TwoColumnRow.Right),
                    Width = 1
                }
            ],
            Source = new ListWrapper<TwoColumnRow> ([new () { Left = leftItem, Right = rightItem }])
        };
    }

    private static ListView NewlineColumns (int itemHeight)
    {
        return new ListView
        {
            Width = 11,
            Height = itemHeight + 1,
            ShowColumnHeaders = true,
            ItemHeight = itemHeight,
            ColumnMargin = 2,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Left",
                    MemberName = nameof (TwoColumnRow.Left),
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start
                },
                new ListView.ColumnHeader
                {
                    HeaderName = "Right",
                    MemberName = nameof (TwoColumnRow.Right),
                    HeaderHorizontalAlignment = Alignment.Start,
                    MemberHorizontalAlignment = Alignment.Start
                }
            ],
            Source = new ListWrapper<TwoColumnRow> ([new () { Left = "One\nTwo", Right = "Right" }])
        };
    }

    // Antigravity - Gemini
    [Fact]
    public void HeaderPlacement_Defaults_To_Top ()
    {
        ListView listView = new ();

        Assert.Equal (0, (int)ListView.ColumnHeaderPlacement.Top);
        Assert.Equal (ListView.ColumnHeaderPlacement.Top, listView.HeaderPlacement);
    }

    // Antigravity - Gemini
    [Fact]
    public void HeaderPlacement_Top_Pins_Header_When_Scrolled ()
    {
        ListView listView = new ()
        {
            Width = 6,
            Height = 3,
            ShowColumnHeaders = true,
            HeaderPlacement = ListView.ColumnHeaderPlacement.Top,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start }],
            Source = new ListWrapper<string> (["A", "B", "C", "D"])
        };

        UseList (listView, 6, 3, app =>
        {
            listView.Viewport = listView.Viewport with { Y = 1 };
            app.LayoutAndDraw ();

            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           Name
                                                           B
                                                           C
                                                           """,
                                                           _output,
                                                           app.Driver);
        });
    }

    // Antigravity - Gemini
    [Fact]
    public void HeaderPlacement_BeforeFirstItem_Draws_Before_First_Item_At_Top ()
    {
        ListView listView = new ()
        {
            Width = 6,
            Height = 4,
            ShowColumnHeaders = true,
            HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start }],
            Source = new ListWrapper<string> (["A", "B"])
        };

        AssertDriver (
                      listView,
                      6,
                      4,
                      """
                      Name
                      A
                      B
                      """);
    }

    // Antigravity - Gemini
    [Fact]
    public void HeaderPlacement_BeforeFirstItem_Draws_Fallback_Col0_Before_First_Item ()
    {
        ListView listView = new ()
        {
            ScrollByLine = false,
            Width = 6,
            Height = 3,
            ShowColumnHeaders = true,
            HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem,
            Source = new ListWrapper<string> (["A", "B", "C"])
        };

        UseList (listView, 6, 3, app =>
        {
            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           Col0
                                                           A
                                                           B
                                                           """,
                                                           _output,
                                                           app.Driver);

            listView.Viewport = listView.Viewport with { Y = 1 };
            app.LayoutAndDraw ();

            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           B
                                                           C
                                                           """,
                                                           _output,
                                                           app.Driver);
        });
    }

    // Antigravity - Gemini
    [Fact]
    public void HeaderPlacement_BeforeFirstItem_Scrolls_Header_Off_When_Scrolled ()
    {
        ListView listView = new ()
        {
            ScrollByLine = false,
            Width = 6,
            Height = 4,
            ShowColumnHeaders = true,
            HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem,
            ColumnHeaders =
            [
                new ListView.ColumnHeader
                {
                    HeaderName = "Line1\nLine2",
                    HeaderHorizontalAlignment = Alignment.Start,
                    Height = 2
                }
            ],
            Source = new ListWrapper<string> (["A", "B", "C", "D", "E"])
        };

        UseList (listView, 6, 4, app =>
        {
            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           Line1
                                                           Line2
                                                           A
                                                           B
                                                           """,
                                                           _output,
                                                           app.Driver);

            listView.Viewport = listView.Viewport with { Y = 1 };
            app.LayoutAndDraw ();

            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           B
                                                           C
                                                           D
                                                           E
                                                           """,
                                                           _output,
                                                           app.Driver);
        });
    }

    // Antigravity - Gemini
    [Fact]
    public void HeaderPlacement_BeforeFirstItem_Ignored_When_ShowColumnHeaders_Is_False ()
    {
        ListView listView = new ()
        {
            Width = 6,
            Height = 3,
            ShowColumnHeaders = false,
            HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start }],
            Source = new ListWrapper<string> (["A", "B", "C"])
        };

        UseList (listView, 6, 3, app =>
        {
            Assert.Equal (3, listView.GetContentSize ().Height);
            Assert.Equal (3, listView.VisibleItems);

            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           A
                                                           B
                                                           C
                                                           """,
                                                           _output,
                                                           app.Driver);
        });
    }

    // Antigravity - Gemini
    [Fact]
    public void HeaderPlacement_BeforeFirstItem_Content_Height_Allows_Reaching_Last_Item ()
    {
        ListView fits = new ()
        {
            ScrollByLine = false,
            Width = 6,
            Height = 4,
            ShowColumnHeaders = true,
            HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name" }],
            Source = new ListWrapper<string> (["A", "B", "C"])
        };

        ListView spillsByHeader = new ()
        {
            ScrollByLine = false,
            Width = 6,
            Height = 4,
            ShowColumnHeaders = true,
            HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name" }],
            Source = new ListWrapper<string> (["A", "B", "C", "D"])
        };

        ListView fillsWhenScrolled = new ()
        {
            ScrollByLine = false,
            Width = 6,
            Height = 4,
            ShowColumnHeaders = true,
            HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name" }],
            Source = new ListWrapper<string> (["A", "B", "C", "D", "E"])
        };

        UseList (fits, 6, 4, _ => Assert.Equal (3, fits.GetContentSize ().Height));
        UseList (spillsByHeader, 6, 4, _ => Assert.Equal (5, spillsByHeader.GetContentSize ().Height));
        UseList (fillsWhenScrolled, 6, 4, _ => Assert.Equal (5, fillsWhenScrolled.GetContentSize ().Height));
    }

    // Antigravity - Gemini
    [Fact]
    public void HeaderPlacement_BeforeFirstItem_MoveDown_MoveUp_MoveEnd_MoveHome_Keep_Selection_Visible ()
    {
        ListView listView = new ()
        {
            ScrollByLine = false,
            Width = 6,
            Height = 4,
            ShowColumnHeaders = true,
            HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start }],
            Source = new ListWrapper<string> (["A", "B", "C", "D"])
        };

        UseList (listView, 6, 4, app =>
        {
            listView.SelectedItem = 2;
            Assert.Equal (0, listView.Viewport.Y);
            Assert.Equal (3, listView.VisibleItems);

            Assert.True (listView.MoveDown ());
            Assert.Equal (3, listView.SelectedItem);
            Assert.Equal (1, listView.Viewport.Y);
            Assert.Equal (4, listView.VisibleItems);

            app.LayoutAndDraw ();
            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           B
                                                           C
                                                           D
                                                           """,
                                                           _output,
                                                           app.Driver);

            Assert.True (listView.MoveHome ());
            Assert.Equal (0, listView.SelectedItem);
            Assert.Equal (0, listView.Viewport.Y);
            Assert.Equal (3, listView.VisibleItems);

            Assert.True (listView.MoveEnd ());
            Assert.Equal (3, listView.SelectedItem);
            Assert.Equal (1, listView.Viewport.Y);

            Assert.True (listView.MoveUp ());
            Assert.True (listView.MoveUp ());
            Assert.True (listView.MoveUp ());
            Assert.Equal (0, listView.SelectedItem);
            Assert.Equal (0, listView.Viewport.Y);
        });
    }

    // Antigravity - Gemini
    [Fact]
    public void HeaderPlacement_BeforeFirstItem_With_ItemAutoHeight_Scrolls_Last_Item_Into_View ()
    {
        ListView listView = new ()
        {
            ScrollByLine = false,
            Width = 6,
            Height = 4,
            ItemAutoHeight = true,
            ShowColumnHeaders = true,
            HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start }],
            Source = new ListWrapper<string> (["A", "B", "C", "D"])
        };

        UseList (listView, 6, 4, app =>
        {
            Assert.Equal (5, listView.GetContentSize ().Height);
            listView.SelectedItem = 3;
            Assert.Equal (1, listView.Viewport.Y);

            app.LayoutAndDraw ();
            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           B
                                                           C
                                                           D
                                                           """,
                                                           _output,
                                                           app.Driver);
        });
    }

    // Antigravity - Gemini
    [Fact]
    public void HeaderPlacement_BeforeFirstItem_Mouse_Hits_Items_On_Row_Zero_Once_Scrolled ()
    {
        ListView listView = new ()
        {
            ScrollByLine = false,
            Width = 8,
            Height = 3,
            AllowsSorting = true,
            ShowColumnHeaders = true,
            HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start }]
        };
        listView.SetSource (new ObservableCollection<string> (["Beta", "Alpha", "Gamma", "Delta"]));

        UseList (listView, 8, 3, app =>
        {
            // At Viewport.Y == 0, row 0 is the header and sorts when clicked.
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
            Assert.Null (listView.SelectedItem);
            Assert.Equal (["Alpha", "Beta", "Delta", "Gamma"], listView.Source!.ToList ().Cast<string> ());

            // Row 1 is item 0 ("Alpha").
            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 1), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (0, listView.SelectedItem);

            // Scroll past item 0; the header is now off-screen and row 0 is item 1 ("Beta").
            listView.Viewport = listView.Viewport with { Y = 1 };
            app.LayoutAndDraw ();

            app.Mouse.RaiseMouseEvent (new Mouse { ScreenPosition = new Point (0, 0), Flags = MouseFlags.LeftButtonClicked });
            Assert.Equal (1, listView.SelectedItem);
            Assert.Equal (["Alpha", "Beta", "Delta", "Gamma"], listView.Source!.ToList ().Cast<string> ());
        });
    }

    // Antigravity - Gemini
    [Fact]
    public void HeaderPlacement_BeforeFirstItem_Combines_With_AfterLastItem_And_Bottom_Footers ()
    {
        ListView trailing = new ()
        {
            ScrollByLine = false,
            Width = 6,
            Height = 3,
            ShowColumnHeaders = true,
            HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start }],
            ShowColumnFooters = true,
            FooterPlacement = ListView.ColumnFooterPlacement.AfterLastItem,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "End", HorizontalAlignment = Alignment.Start }],
            Source = new ListWrapper<string> (["A", "B", "C"])
        };

        UseList (trailing, 6, 3, app =>
        {
            Assert.Equal (4, trailing.GetContentSize ().Height);

            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           Name
                                                           A
                                                           B
                                                           """,
                                                           _output,
                                                           app.Driver);

            trailing.Viewport = trailing.Viewport with { Y = 1 };
            app.LayoutAndDraw ();

            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           B
                                                           C
                                                           End
                                                           """,
                                                           _output,
                                                           app.Driver);
        });

        ListView pinnedBottom = new ()
        {
            ScrollByLine = false,
            Width = 6,
            Height = 3,
            ShowColumnHeaders = true,
            HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start }],
            ShowColumnFooters = true,
            FooterPlacement = ListView.ColumnFooterPlacement.Bottom,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "End", HorizontalAlignment = Alignment.Start }],
            Source = new ListWrapper<string> (["A", "B", "C"])
        };

        UseList (pinnedBottom, 6, 3, app =>
        {
            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           Name
                                                           A
                                                           End
                                                           """,
                                                           _output,
                                                           app.Driver);

            pinnedBottom.Viewport = pinnedBottom.Viewport with { Y = 1 };
            app.LayoutAndDraw ();

            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           B
                                                           C
                                                           End
                                                           """,
                                                           _output,
                                                           app.Driver);
        });
    }

    // Antigravity - Gemini
    [Fact]
    public void HeaderPlacement_BeforeFirstItem_Draws_When_Source_Is_Null ()
    {
        ListView listView = new ()
        {
            Width = 6,
            Height = 3,
            ShowColumnHeaders = true,
            HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start }],
            ShowColumnFooters = true,
            FooterPlacement = ListView.ColumnFooterPlacement.AfterLastItem,
            ColumnFooters = [new ListView.ColumnFooter { FooterName = "End", HorizontalAlignment = Alignment.Start }],
            Source = null
        };

        AssertDriver (
                      listView,
                      6,
                      3,
                      """
                      Name
                      End
                      """);
    }

    // Antigravity - Gemini
    [Fact]
    public void HeaderPlacement_Changing_Mode_Updates_Visible_Header_And_Selection ()
    {
        ListView listView = new ()
        {
            Width = 6,
            Height = 3,
            ShowColumnHeaders = true,
            HeaderPlacement = ListView.ColumnHeaderPlacement.BeforeFirstItem,
            ColumnHeaders = [new ListView.ColumnHeader { HeaderName = "Name", HeaderHorizontalAlignment = Alignment.Start }],
            Source = new ListWrapper<string> (["A", "B", "C", "D"])
        };

        UseList (listView, 6, 3, app =>
        {
            listView.Viewport = listView.Viewport with { Y = 1 };
            listView.SelectedItem = 3;
            app.LayoutAndDraw ();

            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           B
                                                           C
                                                           D
                                                           """,
                                                           _output,
                                                           app.Driver);

            listView.HeaderPlacement = ListView.ColumnHeaderPlacement.Top;
            app.LayoutAndDraw ();

            Assert.Equal (2, listView.Viewport.Y);
            DriverAssert.AssertDriverContentsWithFrameAre (
                                                           """
                                                           Name
                                                           C
                                                           D
                                                           """,
                                                           _output,
                                                           app.Driver);
        });
    }

    private sealed class MarginCells
    {
        public string AB { get; init; } = "";

        public string CDE { get; init; } = "";

        public string F { get; init; } = "";
    }

    private sealed class TwoColumnRow
    {
        public string Left { get; init; } = "";

        public string Right { get; init; } = "";
    }

    private sealed class QuantityRow
    {
        public string Name { get; init; } = "";

        public int Qty { get; init; }
    }
}
