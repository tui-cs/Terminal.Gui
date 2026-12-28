namespace ViewsTests;

/// <summary>
///     Tests the keys that <see cref="TextField"/> adds on macOS, where the system takes Ctrl with the arrow keys to
///     switch between spaces and many keyboards have no Home and End keys.
/// </summary>
[Trait ("Category", "Input")]
public class TextFieldMacKeyBindingTests
{
    // In the middle of "two", so that every command has somewhere to go
    private const int START = 5;

    // The key added on macOS, the command, and a key that already invokes the command on every platform
    public static TheoryData<string, Command, string> MacKeys =>
        new ()
        {
            { "Alt+CursorLeft", Command.WordLeft, "Ctrl+CursorLeft" },
            { "Alt+CursorRight", Command.WordRight, "Ctrl+CursorRight" },
            { "Alt+Shift+CursorLeft", Command.WordLeftExtend, "Ctrl+Shift+CursorLeft" },
            { "Alt+Shift+CursorRight", Command.WordRightExtend, "Ctrl+Shift+CursorRight" },
            { "Alt+CursorUp", Command.LeftStart, "Home" },
            { "Alt+CursorDown", Command.RightEnd, "End" },
            { "Alt+Shift+CursorUp", Command.LeftStartExtend, "Shift+Home" },
            { "Alt+Shift+CursorDown", Command.RightEndExtend, "Shift+End" }
        };

    // Claude Code - claude-opus-5-6
    [Theory]
    [MemberData (nameof (MacKeys))]
    public void DefaultKeyBindings_HaveKeyOnMacOnly (string macKey, Command command, string _)
    {
        PlatformKeyBinding binding = TextField.DefaultKeyBindings! [command];

        Assert.Contains (Parse (macKey), binding.Macos ?? []);
        Assert.DoesNotContain (Parse (macKey), binding.All ?? []);
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [MemberData (nameof (MacKeys))]
    public void MacKey_DoesTheSameAsExistingKey (string macKey, Command command, string existingKey)
    {
        Assert.SkipUnless (OperatingSystem.IsMacOS (), "These keys are bound on macOS only.");

        (int insertionPoint, string? selected) = PressKey (macKey);

        Assert.Equal (PressKey (existingKey), (insertionPoint, selected));
        Assert.True (insertionPoint != START, $"{command} should have moved the insertion point.");
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void DropDownList_AltCursorDown_StillTogglesList ()
    {
        // DropDownList is a TextField, and already uses this key
        using DropDownList dropDownList = new ();

        Assert.True (dropDownList.KeyBindings.TryGet (Key.CursorDown.WithAlt, out KeyBinding binding));
        Assert.Equal ([Command.Toggle], binding.Commands);
    }

    private static (int InsertionPoint, string? Selected) PressKey (string key)
    {
        using TextField textField = new () { Width = 20, Text = "one two three" };
        textField.InsertionPoint = START;

        textField.NewKeyDownEvent (Parse (key));

        return (textField.InsertionPoint, textField.SelectedText);
    }

    private static Key Parse (string text)
    {
        Assert.True (Key.TryParse (text, out Key key));

        return key;
    }
}
