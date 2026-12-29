using Terminal.Gui.Editor;
using Terminal.Gui.Editor.Document;

namespace DriverTests.Input;

/// <summary>
///     Tests that Ctrl+Alt+CursorUp and Ctrl+Alt+CursorDown (Ctrl+Option on macOS) add a caret to an Editor, so that typing
///     changes several lines at once.
/// </summary>
[Trait ("Category", "Input")]
public class EditorAddCaretKeyTests
{
    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData ("Down", "\u001b[1;7B", new [] { 10, 11, 12 })]
    [InlineData ("Up", "\u001b[1;7A", new [] { 8, 9, 10 })]

    // With the kitty keyboard protocol, the terminal also reports key releases
    [InlineData ("Down with release", "\u001b[1;7:1B\u001b[1;7:3B", new [] { 10, 11, 12 })]
    [InlineData ("Up with release", "\u001b[1;7:1A\u001b[1;7:3A", new [] { 8, 9, 10 })]

    // It also reports pressing and releasing Ctrl and Alt themselves
    [InlineData ("Down with modifiers",
                    "\u001b[57442;5u\u001b[57443;7u\u001b[1;7:1B\u001b[1;7:3B\u001b[57443;5:3u\u001b[57442;1:3u",
                    new [] { 10, 11, 12 })]
    [InlineData ("Up with modifiers",
                    "\u001b[57442;5u\u001b[57443;7u\u001b[1;7:1A\u001b[1;7:3A\u001b[57443;5:3u\u001b[57442;1:3u",
                    new [] { 8, 9, 10 })]
    public void Editor_CtrlAltCursorKeys_AddCarets (string keys, string input, int [] expectedLines)
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        AnsiInputProcessor processor = (AnsiInputProcessor)app.Driver!.GetInputProcessor ();
        processor.TranslateMacKeys = true;
        using Runnable runnable = new () { Width = 40, Height = 30 };
        Editor editor = new () { Width = 20, Height = 25, Document = new TextDocument (string.Join ('\n', Enumerable.Repeat ("aaa bbb ccc", 30))) };
        runnable.Add (editor);
        app.Begin (runnable);
        editor.SetFocus ();
        app.LayoutAndDraw ();

        // Line 10, column 5
        editor.CaretOffset = 125;

        SendInput (processor, input);
        SendInput (processor, input);
        SendInput (processor, "x");

        string [] lines = editor.Document!.Text.Split ('\n');
        int [] changed = [.. Enumerable.Range (0, lines.Length).Where (i => lines [i] == "aaa bxbb ccc")];

        Assert.True (expectedLines.SequenceEqual (changed), $"{keys}: typed on lines {string.Join (", ", changed)}");
    }

    private static void SendInput (AnsiInputProcessor processor, string input)
    {
        foreach (char c in input)
        {
            processor.InputQueue.Enqueue (c);
        }

        processor.ProcessQueue ();
    }
}
