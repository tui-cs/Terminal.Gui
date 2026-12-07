using System.Globalization;
using Terminal.Gui.Drivers;

namespace Terminal.Gui.Text;

internal static class TextDirectionHelper
{
    private static readonly AsyncLocal<Func<CultureInfo?>?> _currentInputCultureProvider = new ();
    internal static Func<CultureInfo?>? CurrentInputCultureProvider
    {
        get => _currentInputCultureProvider.Value;
        set => _currentInputCultureProvider.Value = value;
    }

    private static readonly AsyncLocal<Func<CultureInfo?>?> _keyboardLayoutCultureProvider = new ();
    internal static Func<CultureInfo?>? KeyboardLayoutCultureProvider
    {
        get => _keyboardLayoutCultureProvider.Value;
        set => _keyboardLayoutCultureProvider.Value = value;
    }

    public static TextDirection GetDefaultTextDirection () => GetDefaultTextDirection (ignoreKeyboardLayout: false);

    internal static TextDirection GetDefaultTextDirection (bool ignoreKeyboardLayout)
    {
        return GetCurrentInputCulture (ignoreKeyboardLayout).TextInfo.IsRightToLeft
            ? TextDirection.RightLeft_TopBottom
            : TextDirection.LeftRight_TopBottom;
    }

    public static bool IsCurrentInputLocaleRightToLeft () => GetCurrentInputCulture (ignoreKeyboardLayout: false).TextInfo.IsRightToLeft;

    internal static bool CanReadKeyboardLayout => KeyboardLayoutCultureProvider is { } || OperatingSystem.IsWindows ();

    private static CultureInfo GetCurrentInputCulture (bool ignoreKeyboardLayout)
    {
        if (CurrentInputCultureProvider is { } provider)
        {
            CultureInfo? providedCulture = provider ();
            if (providedCulture is { })
            {
                return providedCulture;
            }
        }

        if (!ignoreKeyboardLayout && GetCurrentKeyboardLayoutCulture () is { } layoutCulture)
        {
            return layoutCulture;
        }

        CultureInfo culture = Thread.CurrentThread.CurrentUICulture;

        if (culture.TextInfo.IsRightToLeft)
        {
            return culture;
        }

        return Thread.CurrentThread.CurrentCulture;
    }

    private static CultureInfo? GetCurrentKeyboardLayoutCulture ()
    {
        if (KeyboardLayoutCultureProvider is { } provider)
        {
            return provider ();
        }

        if (!OperatingSystem.IsWindows ())
        {
            return null;
        }

        // The terminal's foreground window receives the keystrokes, often in a different process.
        int languageId = WindowsKeyboardLayout.GetForegroundInputLanguageId ();

        return languageId != 0
                   ? GetCultureForLanguageId (languageId)
                   : ParseWindowsKeyboardLayoutCulture (WindowsKeyboardLayout.GetKeyboardLayoutName ());
    }

    internal static CultureInfo? ParseWindowsKeyboardLayoutCulture (string? layoutName)
    {
        if (!int.TryParse (layoutName, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int klid))
        {
            return null;
        }

        // The layout variant occupies the high word. The low word identifies the language.
        return GetCultureForLanguageId (klid & 0xffff);
    }

    private static CultureInfo? GetCultureForLanguageId (int langId)
    {
        try
        {
            return CultureInfo.GetCultureInfo (langId);
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }
}
