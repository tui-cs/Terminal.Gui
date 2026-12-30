namespace Terminal.Gui.Drivers;

/// <summary>
///     Translates the macOS Option (Alt) navigation keys into the keys that views already use on every platform, so views
///     don't need key bindings of their own for macOS.
/// </summary>
/// <remarks>
///     By default, macOS uses Ctrl with CursorLeft, CursorRight, Home and End for its own shortcuts, so they never reach
///     the application. Option takes the place of Ctrl for these keys.
///     <para>
///         Some terminals use Shift+PageUp and Shift+PageDown to scroll their own window (e.g. iTerm2). Adding Option lets
///         these keys reach the application, so Option is removed from them.
///     </para>
///     <para>
///         Option with CursorUp and CursorDown is left alone, because views use Alt+CursorDown (e.g. DropDownList).
///     </para>
/// </remarks>
internal static class MacKeyTranslator
{
    /// <summary>
    ///     Replaces Alt with Ctrl for CursorLeft, CursorRight, Home and End, and removes Alt from PageUp and PageDown. Shift is
    ///     kept. Any other key, and any key with Ctrl, is returned unchanged.
    /// </summary>
    /// <param name="key">The key read from the terminal.</param>
    /// <returns>The key to send to the views.</returns>
    public static Key Translate (Key key)
    {
        if (!key.IsAlt || key.IsCtrl)
        {
            return key;
        }

        return key.NoAlt.NoShift.KeyCode switch
               {
                   KeyCode.CursorLeft or KeyCode.CursorRight or KeyCode.Home or KeyCode.End => key.NoAlt.WithCtrl,
                   KeyCode.PageUp or KeyCode.PageDown => key.NoAlt,
                   _ => key
               };
    }
}
