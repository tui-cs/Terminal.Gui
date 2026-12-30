namespace DriverTests.Input;

/// <summary>
///     Tests that the macOS Option navigation keys reach the views as the keys they already use.
/// </summary>
[Trait ("Category", "Input")]
public class MacKeyTranslatorTests
{
    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (KeyCode.CursorLeft | KeyCode.AltMask, KeyCode.CursorLeft | KeyCode.CtrlMask)]
    [InlineData (KeyCode.CursorRight | KeyCode.AltMask, KeyCode.CursorRight | KeyCode.CtrlMask)]
    [InlineData (KeyCode.CursorLeft | KeyCode.AltMask | KeyCode.ShiftMask, KeyCode.CursorLeft | KeyCode.CtrlMask | KeyCode.ShiftMask)]
    [InlineData (KeyCode.CursorRight | KeyCode.AltMask | KeyCode.ShiftMask, KeyCode.CursorRight | KeyCode.CtrlMask | KeyCode.ShiftMask)]
    [InlineData (KeyCode.Home | KeyCode.AltMask, KeyCode.Home | KeyCode.CtrlMask)]
    [InlineData (KeyCode.End | KeyCode.AltMask, KeyCode.End | KeyCode.CtrlMask)]
    [InlineData (KeyCode.Home | KeyCode.AltMask | KeyCode.ShiftMask, KeyCode.Home | KeyCode.CtrlMask | KeyCode.ShiftMask)]
    [InlineData (KeyCode.End | KeyCode.AltMask | KeyCode.ShiftMask, KeyCode.End | KeyCode.CtrlMask | KeyCode.ShiftMask)]
    [InlineData (KeyCode.PageUp | KeyCode.AltMask, KeyCode.PageUp)]
    [InlineData (KeyCode.PageDown | KeyCode.AltMask, KeyCode.PageDown)]
    [InlineData (KeyCode.PageUp | KeyCode.AltMask | KeyCode.ShiftMask, KeyCode.PageUp | KeyCode.ShiftMask)]
    [InlineData (KeyCode.PageDown | KeyCode.AltMask | KeyCode.ShiftMask, KeyCode.PageDown | KeyCode.ShiftMask)]
    public void Translate_NavigationKeys_ReturnsKeyViewsUse (KeyCode input, KeyCode expected) =>
        Assert.Equal (expected, MacKeyTranslator.Translate (new Key (input)).KeyCode);

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (KeyCode.CursorLeft)]
    [InlineData (KeyCode.CursorLeft | KeyCode.ShiftMask)]
    [InlineData (KeyCode.CursorLeft | KeyCode.CtrlMask)]
    [InlineData (KeyCode.CursorLeft | KeyCode.CtrlMask | KeyCode.AltMask)]
    [InlineData (KeyCode.CursorUp | KeyCode.AltMask)]
    [InlineData (KeyCode.CursorDown | KeyCode.AltMask)]
    [InlineData (KeyCode.CursorUp | KeyCode.AltMask | KeyCode.ShiftMask)]
    [InlineData (KeyCode.CursorDown | KeyCode.AltMask | KeyCode.ShiftMask)]
    [InlineData (KeyCode.Home | KeyCode.CtrlMask | KeyCode.AltMask)]
    [InlineData (KeyCode.End | KeyCode.CtrlMask | KeyCode.AltMask)]
    [InlineData (KeyCode.CursorUp | KeyCode.CtrlMask | KeyCode.AltMask)]
    [InlineData (KeyCode.CursorDown | KeyCode.CtrlMask | KeyCode.AltMask)]
    [InlineData (KeyCode.PageUp | KeyCode.CtrlMask | KeyCode.AltMask)]
    [InlineData (KeyCode.PageUp | KeyCode.ShiftMask)]
    [InlineData (KeyCode.B | KeyCode.AltMask)]
    [InlineData (KeyCode.F | KeyCode.AltMask)]
    public void Translate_OtherKeys_AreUnchanged (KeyCode input) => Assert.Equal (input, MacKeyTranslator.Translate (new Key (input)).KeyCode);

    // Claude Code - claude-opus-5-6
    [Fact]
    public void Translate_KeepsEventType ()
    {
        Key release = new (Key.CursorLeft.WithAlt) { EventType = KeyEventType.Release };

        Assert.Equal (KeyEventType.Release, MacKeyTranslator.Translate (release).EventType);
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData ("\u001b[1;3D", 4, null)]
    [InlineData ("\u001b[1;3C", 8, null)]
    [InlineData ("\u001b[1;4D", 4, "t")]
    [InlineData ("\u001b[1;4C", 8, "wo ")]
    [InlineData ("\u001b[1;3H", 0, null)]
    [InlineData ("\u001b[1;3F", 13, null)]
    [InlineData ("\u001b[1;4H", 0, "one t")]
    [InlineData ("\u001b[1;4F", 13, "wo three")]
    public void TextField_OptionKeys_MoveAndSelect (string input, int expectedInsertionPoint, string? expectedSelection)
    {
        using IApplication app = CreateApp (true);
        using Runnable runnable = new () { Width = 40, Height = 10 };
        TextField textField = new () { Width = 20, Text = "one two three" };
        runnable.Add (textField);
        app.Begin (runnable);
        textField.SetFocus ();

        // Getting the focus selects all the text
        textField.ClearAllSelection ();
        textField.InsertionPoint = 5;

        SendInput (app, input);

        Assert.Equal (expectedInsertionPoint, textField.InsertionPoint);
        Assert.Equal (expectedSelection, textField.SelectedText);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void DropDownList_OptionDown_OpensList ()
    {
        using IApplication app = CreateApp (true);
        using Runnable runnable = new () { Width = 40, Height = 10 };
        DropDownList dropDownList = new () { Width = 15, Source = new ListWrapper<string> (["one", "two", "three"]) };
        runnable.Add (dropDownList);
        app.Begin (runnable);
        dropDownList.SetFocus ();
        app.LayoutAndDraw ();
        Assert.Null (app.Popovers!.GetActivePopover ());

        SendInput (app, "\u001b[1;3B");

        Assert.NotNull (app.Popovers!.GetActivePopover ());
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (true, KeyCode.CursorLeft | KeyCode.CtrlMask)]
    [InlineData (false, KeyCode.CursorLeft | KeyCode.AltMask)]
    public void Processor_TranslatesOnlyWhenEnabled (bool translate, KeyCode expected)
    {
        using IApplication app = CreateApp (translate);
        List<KeyCode> keys = [];
        app.Driver!.GetInputProcessor ().KeyDown += (_, key) => keys.Add (key.KeyCode);

        SendInput (app, "\u001b[1;3D");

        Assert.Equal ([expected], keys);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void Processor_TranslatesOnlyOnMacByDefault ()
    {
        using AnsiInputProcessor processor = new (null!);

        Assert.Equal (OperatingSystem.IsMacOS (), processor.TranslateMacKeys);
    }

    private static IApplication CreateApp (bool translateMacKeys)
    {
        IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        ((AnsiInputProcessor)app.Driver!.GetInputProcessor ()).TranslateMacKeys = translateMacKeys;

        return app;
    }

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
