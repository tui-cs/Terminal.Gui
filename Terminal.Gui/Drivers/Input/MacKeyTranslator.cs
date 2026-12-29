namespace Terminal.Gui.Drivers;

/// <summary>
///     Translates the macOS Option (Alt) navigation keys into the keys that views already use on every platform, so views
///     don't need key bindings of their own for macOS.
/// </summary>
/// <remarks>
///     By default, macOS uses Ctrl with CursorLeft, CursorRight, Home and End for its own shortcuts, so they never reach
///     the application. Option with the cursor keys takes their place.
///     <para>
///         Some terminals use Shift+PageUp and Shift+PageDown to scroll their own window (e.g. iTerm2). Adding Option lets
///         these keys reach the application, so Option is removed from them. Home and End work the same way, so Option
///         never changes what these four keys do.
///     </para>
/// </remarks>
internal static class MacKeyTranslator
{
    /// <summary>
    ///     Translates Alt with a cursor key into Ctrl with CursorLeft, CursorRight, Home or End, and removes Alt from Home,
    ///     End, PageUp and PageDown. Shift is kept. Any other key is returned unchanged.
    /// </summary>
    /// <param name="key">The key read from the terminal.</param>
    /// <returns>The key to send to the views.</returns>
    public static Key Translate (Key key)
    {
        if (!key.IsAlt || key.IsCtrl)
        {
            return key;
        }

        if (key.NoAlt.NoShift.KeyCode is KeyCode.Home or KeyCode.End or KeyCode.PageUp or KeyCode.PageDown)
        {
            return key.NoAlt;
        }

        KeyCode? translated = key.NoAlt.NoShift.KeyCode switch
                              {
                                  KeyCode.CursorLeft => KeyCode.CursorLeft,
                                  KeyCode.CursorRight => KeyCode.CursorRight,
                                  KeyCode.CursorUp => KeyCode.Home,
                                  KeyCode.CursorDown => KeyCode.End,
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
