using Terminal.Gui.Editor;
using Terminal.Gui.Editor.Document;

namespace DriverTests.Input;

/// <summary>
///     Tests every macOS Option navigation key in the format that Rio sends, with a private-use character as its text.
///     See https://github.com/raphamorim/rio/issues/2222.
/// </summary>
[Trait ("Category", "Input")]
public class MacKeyWithAssociatedTextTests
{
    // The caret starts at line 10, column 5, of 30 lines of 12 characters, in a view that shows 5 lines. Moving by word,
    // line, page and to the start or end of the text all end at a different offset.
    private const int START = 125;

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData ("Option+Left", "\u001b[1;3;63234D", 124, false)]
    [InlineData ("Option+Right", "\u001b[1;3;63235C", 128, false)]
    [InlineData ("Option+Up", "\u001b[1;3;63232A", START, false)]
    [InlineData ("Option+Down", "\u001b[1;3;63233B", START, false)]
    [InlineData ("Option+Fn+Left", "\u001b[1;3;63273H", 0, false)]
    [InlineData ("Option+Fn+Right", "\u001b[1;3;63275F", 359, false)]
    [InlineData ("Option+Fn+Up", "\u001b[5;3;63276~", 65, false)]
    [InlineData ("Option+Fn+Down", "\u001b[6;3;63277~", 185, false)]
    [InlineData ("Option+Shift+Left", "\u001b[1;4;63234D", 124, true)]
    [InlineData ("Option+Shift+Right", "\u001b[1;4;63235C", 128, true)]
    [InlineData ("Option+Shift+Up", "\u001b[1;4;63232A", START, false)]
    [InlineData ("Option+Shift+Down", "\u001b[1;4;63233B", START, false)]
    [InlineData ("Option+Shift+Fn+Left", "\u001b[1;4;63273H", 0, true)]
    [InlineData ("Option+Shift+Fn+Right", "\u001b[1;4;63275F", 359, true)]
    [InlineData ("Option+Shift+Fn+Up", "\u001b[5;4;63276~", 65, true)]
    [InlineData ("Option+Shift+Fn+Down", "\u001b[6;4;63277~", 185, true)]
    public void Editor_OptionKeysWithAssociatedText_MoveAndSelect (string keys, string input, int expectedCaret, bool selects)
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
