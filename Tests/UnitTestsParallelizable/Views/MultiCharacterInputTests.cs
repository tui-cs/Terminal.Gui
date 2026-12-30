using System.Collections.Concurrent;

namespace ViewsTests;

/// <summary>
///     Tests that text made of several characters is inserted when it arrives in a single key event. Terminals that
///     support the kitty keyboard protocol can send a word picked in an input method (e.g. Chinese Pinyin) this way.
/// </summary>
[Trait ("Category", "Input")]
public class MultiCharacterInputTests
{
    // Sent by iTerm2 3.7.11 when a candidate is picked with the '1' key: the key press with the picked text, then the
    // key release
    private const string SINGLE = "\u001b[49;;21956u\u001b[49;1:3u";
    private const string WORD = "\u001b[49;;20320:22909u\u001b[49;1:3u";

    // The same word with no known key. The protocol uses the key number 0 for this
    private const string WORD_WITHOUT_KEY = "\u001b[0;;20320:22909u";

    // 'e' + combining acute accent, then a family emoji made of several code points
    private const string GRAPHEME_CLUSTERS = "\u001b[49;;101:769:128104:8205:128105:8205:128102u";

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (SINGLE, "嗄")]
    [InlineData (WORD, "你好")]
    [InlineData (WORD_WITHOUT_KEY, "你好")]
    [InlineData (GRAPHEME_CLUSTERS, "e\u0301👨‍👩‍👦")]
    [InlineData (WORD + WORD, "你好你好")]
    public void TextField_InsertsTextOfKeyEvent (string input, string expected)
    {
        TextField textField = new () { Width = 20 };

        SendInput (textField, input);

        Assert.Equal (expected, textField.Text);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void TextField_MultiCharacterText_IsInsertedAtInsertionPoint ()
    {
        TextField textField = new () { Width = 20, Text = "ab" };

        SendInput (textField,
                   WORD,
                   () =>
                   {
                       // Text that is selected would be replaced
                       textField.ClearAllSelection ();
                       textField.InsertionPoint = 1;
                   });

        Assert.Equal ("a你好b", textField.Text);
        Assert.Equal (3, textField.InsertionPoint);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void KeyDown_MultiCharacterText_IsRaisedOncePerCharacter ()
    {
        View view = new () { CanFocus = true };
        List<string> down = [];
        List<Key> up = [];
        view.KeyDown += (_, key) => down.Add (key.GetPrintableText ());
        view.KeyUp += (_, key) => up.Add (key);

        SendInput (view, WORD);

        Assert.Equal (["你", "好"], down);
        Assert.Equal ([Key.D1], up);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void KeyDown_MultiCharacterText_DoesNotInvokeBindingsOfThePickingKey ()
    {
        // The space bar picks a candidate too, and is bound to Command.Activate by default
        View view = new () { CanFocus = true };
        var activated = 0;
        view.Activating += (_, _) => activated++;

        SendInput (view, "\u001b[32;;20320:22909u");

        Assert.Equal (0, activated);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void KeyDown_SingleCharacterText_KeepsKey ()
    {
        View view = new () { CanFocus = true };
        List<Key> down = [];
        view.KeyDown += (_, key) => down.Add (key);

        SendInput (view, SINGLE);

        Key key = Assert.Single (down);
        Assert.Equal (Key.D1, key);
        Assert.Equal ("嗄", key.AssociatedText);
    }

    /// <summary>Sends raw terminal input through the whole input pipeline to a focused view.</summary>
    private static void SendInput (View view, string input, Action? beforeInput = null)
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        using Runnable runnable = new ();
        runnable.Add (view);
        app.Begin (runnable);
        view.SetFocus ();
        beforeInput?.Invoke ();

        IInputProcessor processor = app.Driver!.GetInputProcessor ();
        ConcurrentQueue<char> queue = ((AnsiInputProcessor)processor).InputQueue;

        foreach (char ch in input)
        {
            queue.Enqueue (ch);
        }

        processor.ProcessQueue ();
    }
}
