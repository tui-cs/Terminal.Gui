using Terminal.Gui.Editor;
using Terminal.Gui.Editor.Document;

namespace DriverTests.Input;

/// <summary>
///     Tests what every macOS Option navigation key does in a multi-line editor, with and without Shift.
/// </summary>
[Trait ("Category", "Input")]
public class MacKeyEditorTests
{
    // The caret starts at line 10, column 5, of 30 lines of 12 characters, in a view that shows 5 lines. Moving by word,
    // line, page and to the start or end of the text all end at a different offset.
    private const int START = 125;

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData ("Option+Left", "\u001b[1;3D", 124, false)]
    [InlineData ("Option+Right", "\u001b[1;3C", 128, false)]
    [InlineData ("Option+Up", "\u001b[1;3A", START, false)]
    [InlineData ("Option+Down", "\u001b[1;3B", START, false)]
    [InlineData ("Option+Fn+Left", "\u001b[1;3H", 0, false)]
    [InlineData ("Option+Fn+Right", "\u001b[1;3F", 359, false)]
    [InlineData ("Option+Fn+Up", "\u001b[5;3~", 65, false)]
    [InlineData ("Option+Fn+Down", "\u001b[6;3~", 185, false)]
    [InlineData ("Option+Shift+Left", "\u001b[1;4D", 124, true)]
    [InlineData ("Option+Shift+Right", "\u001b[1;4C", 128, true)]
    [InlineData ("Option+Shift+Up", "\u001b[1;4A", START, false)]
    [InlineData ("Option+Shift+Down", "\u001b[1;4B", START, false)]
    [InlineData ("Option+Shift+Fn+Left", "\u001b[1;4H", 0, true)]
    [InlineData ("Option+Shift+Fn+Right", "\u001b[1;4F", 359, true)]
    [InlineData ("Option+Shift+Fn+Up", "\u001b[5;4~", 65, true)]
    [InlineData ("Option+Shift+Fn+Down", "\u001b[6;4~", 185, true)]
    public void Editor_OptionKeys_MoveAndSelect (string keys, string input, int expectedCaret, bool selects)
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        AnsiInputProcessor processor = (AnsiInputProcessor)app.Driver!.GetInputProcessor ();
        processor.TranslateMacKeys = true;
        using Runnable runnable = new () { Width = 40, Height = 10 };
        Editor editor = new () { Width = 20, Height = 5, Document = new TextDocument (string.Join ('\n', Enumerable.Repeat ("aaa bbb ccc", 30))) };
        runnable.Add (editor);
        app.Begin (runnable);
        editor.SetFocus ();
        app.LayoutAndDraw ();
        editor.CaretOffset = START;

        foreach (char c in input)
        {
            processor.InputQueue.Enqueue (c);
        }

        processor.ProcessQueue ();

        Assert.True (expectedCaret == editor.CaretOffset, $"{keys} moved to {editor.CaretOffset}, not to {expectedCaret}");
        Assert.Equal (selects ? Math.Abs (expectedCaret - START) : 0, editor.SelectionLength);
    }
}
