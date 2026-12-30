using System.Collections.ObjectModel;

namespace DriverTests.AnsiHandling;

/// <summary>
///     Tests that arrows and other special keys work when the terminal reports text for them. On macOS, these keys have
///     a private-use character as their text (e.g. U+F702 for the left arrow), and Rio includes it when the kitty
///     keyboard protocol is enabled.
/// </summary>
[Trait ("Category", "Input")]
public class SpecialKeysWithAssociatedTextTests
{
    // Sent by Rio 0.5.32 on macOS for Shift+Left: Shift press, Left press with its text, Left release, Shift release
    private const string SHIFT_LEFT = "\u001b[57441;2u\u001b[1;2;63234D\u001b[1;2:3D\u001b[57441;1:3u";

    // The page keys in the same format: the key press with its text, then the key release
    private const string PAGE_UP = "\u001b[5;1;63276~\u001b[5;1:3~";
    private const string PAGE_DOWN = "\u001b[6;1;63277~\u001b[6;1:3~";

    // Claude Code - claude-opus-5-6
    [Fact]
    public void TextField_ShiftLeft_WithAssociatedText_ExtendsSelection ()
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        using Runnable runnable = new () { Width = 40, Height = 10 };
        TextField textField = new () { Width = 20, Text = "hello" };
        runnable.Add (textField);
        app.Begin (runnable);
        textField.SetFocus ();
        textField.ClearAllSelection ();
        textField.InsertionPoint = 3;

        SendInput (app, SHIFT_LEFT);

        Assert.Equal ("l", textField.SelectedText);
        Assert.Equal (2, textField.InsertionPoint);
        Assert.Equal ("hello", textField.Text);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void ListView_PageKeys_WithAssociatedText_MoveOnePage ()
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        using Runnable runnable = new () { Width = 40, Height = 10 };
        ListView listView = new () { Width = 20, Height = 5 };
        listView.SetSource (new ObservableCollection<string> (Enumerable.Range (0, 50).Select (i => $"Item {i}")));
        runnable.Add (listView);
        app.Begin (runnable);
        listView.SetFocus ();
        app.LayoutAndDraw ();
        listView.SelectedItem = 0;

        SendInput (app, PAGE_DOWN);
        int? afterPageDown = listView.SelectedItem;
        SendInput (app, PAGE_UP);

        Assert.Equal (5, afterPageDown);
        Assert.Equal (0, listView.SelectedItem);
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData ("\u001b[1;2;63234D", KeyCode.CursorLeft | KeyCode.ShiftMask, KeyEventType.Press)]
    [InlineData ("\u001b[1;2;63235C", KeyCode.CursorRight | KeyCode.ShiftMask, KeyEventType.Press)]
    [InlineData ("\u001b[1;2:2;63234D", KeyCode.CursorLeft | KeyCode.ShiftMask, KeyEventType.Repeat)]
    [InlineData ("\u001b[1;1;63273H", KeyCode.Home, KeyEventType.Press)]
    [InlineData ("\u001b[1;;63273H", KeyCode.Home, KeyEventType.Press)]
    [InlineData ("\u001b[1;1;63275F", KeyCode.End, KeyEventType.Press)]
    [InlineData ("\u001b[5;1;63276~", KeyCode.PageUp, KeyEventType.Press)]
    [InlineData ("\u001b[5;2;63276~", KeyCode.PageUp | KeyCode.ShiftMask, KeyEventType.Press)]
    [InlineData ("\u001b[6;1;63277~", KeyCode.PageDown, KeyEventType.Press)]
    [InlineData ("\u001b[6;2;63277~", KeyCode.PageDown | KeyCode.ShiftMask, KeyEventType.Press)]
    [InlineData ("\u001b[15;1;63240~", KeyCode.F5, KeyEventType.Press)]
    [InlineData ("\u001b[15;;63240~", KeyCode.F5, KeyEventType.Press)]
    public void Parser_AssociatedText_IsIgnored (string input, KeyCode expectedKey, KeyEventType expectedEventType)
    {
        AnsiKeyboardParser parser = new ();

        Key? key = parser.IsKeyboard (input)?.GetKey (input);

        Assert.NotNull (key);
        Assert.Equal (expectedKey, key.KeyCode);
        Assert.Equal (expectedEventType, key.EventType);
        Assert.Empty (key.AssociatedText);
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData ("\u001b[1;D")]
    [InlineData ("\u001b[1;2;D")]
    [InlineData ("\u001b[1;2;63234;1D")]
    [InlineData ("\u001b[15;~")]
    [InlineData ("\u001b[15;2;~")]
    [InlineData ("\u001b[27;5;13~")] // xterm's modifyOtherKeys format for Ctrl+Enter: the last field isn't text
    public void Parser_OtherSequences_AreNotMatched (string input)
    {
        AnsiKeyboardParser parser = new ();

        Assert.Null (parser.IsKeyboard (input));
    }

    /// <summary>Sends raw terminal input through the whole input pipeline.</summary>
    private static void SendInput (IApplication app, string input)
    {
        AnsiInputProcessor processor = (AnsiInputProcessor)app.Driver!.GetInputProcessor ();

        foreach (char c in input)
        {
            processor.InputQueue.Enqueue (c);
        }

        processor.ProcessQueue ();
    }
}
