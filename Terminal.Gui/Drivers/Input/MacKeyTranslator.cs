namespace Terminal.Gui.Drivers;

/// <summary>
///     Translates the macOS keys for moving by word, and to the start and end of the text, into the keys that views
///     already use on every platform, so views don't need key bindings of their own for macOS.
/// </summary>
/// <remarks>
///     By default, macOS uses Ctrl with CursorLeft, CursorRight, Home and End for its own shortcuts, so they never reach
///     the application. Option (Alt) takes the place of Ctrl for these keys. Many Mac keyboards have no Home and End keys,
///     so Option with CursorUp and CursorDown does the same as with Home and End.
///     <para>
///         Some terminals use Shift+PageUp and Shift+PageDown to scroll their own window (e.g. iTerm2). Adding Option lets
///         these keys reach the application, so Option is removed from them.
///     </para>
/// </remarks>
internal static class MacKeyTranslator
{
    /// <summary>
    ///     Translates Alt with CursorLeft, CursorRight, Home, End, CursorUp or CursorDown, with or without Shift, and
    ///     removes Alt from PageUp and PageDown, with or without Shift. Any other key is returned unchanged.
    /// </summary>
    /// <param name="key">The key read from the terminal.</param>
    /// <returns>The key to send to the views.</returns>
    public static Key Translate (Key key)
    {
        if (!key.IsAlt || key.IsCtrl)
        {
            return key;
        }

        if (key.NoAlt.NoShift.KeyCode is KeyCode.PageUp or KeyCode.PageDown)
        {
            return key.NoAlt;
        }

        KeyCode? translated = key.NoAlt.NoShift.KeyCode switch
                              {
                                  KeyCode.CursorLeft => KeyCode.CursorLeft,
                                  KeyCode.CursorRight => KeyCode.CursorRight,
                                  KeyCode.Home or KeyCode.CursorUp => KeyCode.Home,
                                  KeyCode.End or KeyCode.CursorDown => KeyCode.End,
                                  _ => null
                              };

        if (translated is null)
        {
            return key;
        }

        Key result = new Key (key) { KeyCode = translated.Value }.WithCtrl;

        return key.IsShift ? result.WithShift : result;
    }
}
