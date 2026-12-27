using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace ViewBaseTests;

/// <summary>
///     Tests of the <see cref="View.Text"/> and <see cref="View.TextFormatter"/> properties.
/// </summary>
public class TextTests ()
{
    // TextFormatter.Size should be empty unless DimAuto is set or ContentSize is set
    [Theory]
    [InlineData ("", 0, 0)]
    [InlineData (" ", 0, 0)]
    [InlineData ("01234", 0, 0)]
    public void TextFormatter_Size_Default (string text, int expectedW, int expectedH)
    {
        var view = new View ();
        view.Text = text;
        view.Layout ();
        Assert.Equal (new (expectedW, expectedH), view.TextFormatter.ConstrainToSize);
    }

    // TextFormatter.Size should track ContentSize (without DimAuto)
    [Theory]
    [InlineData ("", 1, 1)]
    [InlineData (" ", 1, 1)]
    [InlineData ("01234", 1, 1)]
    public void TextFormatter_Size_Tracks_ContentSize (string text, int expectedW, int expectedH)
    {
        var view = new View ();
        view.SetContentSize (new (1, 1));
        view.Text = text;
        view.Layout ();
        Assert.Equal (new (expectedW, expectedH), view.TextFormatter.ConstrainToSize);
    }

    // Test that View.PreserveTrailingSpaces removes trailing spaces
    [Fact]
    public void PreserveTrailingSpaces_Removes_Trailing_Spaces ()
    {
        var view = new View { Text = "Hello World " };
        Assert.Equal ("Hello World ", view.TextFormatter.Text);

        view.TextFormatter.WordWrap = true;
        view.TextFormatter.ConstrainToSize = new (5, 3);

        view.PreserveTrailingSpaces = false;
        Assert.Equal ($"Hello{Environment.NewLine}World", view.TextFormatter.Format ());

        view.PreserveTrailingSpaces = true;
        Assert.Equal ($"Hello{Environment.NewLine} {Environment.NewLine}World", view.TextFormatter.Format ());
    }

    // View.PreserveTrailingSpaces Gets or sets whether trailing spaces at the end of word-wrapped lines are preserved
    // or not when <see cref="TextFormatter.WordWrap"/> is enabled.
    // If <see langword="true"/> trailing spaces at the end of wrapped lines will be removed when
    // <see cref = "Text" / > is formatted for display.The default is <see langword = "false" / >.
    [Fact]
    public void PreserveTrailingSpaces_Set_Get ()
    {
        var view = new View { Text = "Hello World" };

        Assert.False (view.PreserveTrailingSpaces);

        view.PreserveTrailingSpaces = true;
        Assert.True (view.PreserveTrailingSpaces);
    }

    // Setting TextFormatter DOES NOT update Text
    [Fact]
    public void SettingTextFormatterDoesNotUpdateText ()
    {
        var view = new View ();
        view.TextFormatter.Text = "Hello World";

        Assert.True (string.IsNullOrEmpty (view.Text));
    }

    // Setting Text updates TextFormatter
    [Fact]
    public void SettingTextUpdatesTextFormatter ()
    {
        var view = new View { Text = "Hello World" };

        Assert.Equal ("Hello World", view.Text);
        Assert.Equal ("Hello World", view.TextFormatter.Text);
    }

    // Setting Text does NOT set the HotKey
    [Fact]
    public void Text_Does_Not_Set_HotKey ()
    {
        var view = new View { HotKeySpecifier = (Rune)'_', Text = "_Hello World" };

        Assert.NotEqual (Key.H, view.HotKey);
    }

    // Test that TextFormatter is init only
    [Fact]
    public void TextFormatterIsInitOnly ()
    {
        var view = new View ();

        // Use reflection to ensure the TextFormatter property is `init` only
        Assert.Contains (
                         typeof (IsExternalInit),
                         typeof (View).GetMethod ("set_TextFormatter")
                                      ?.ReturnParameter.GetRequiredCustomModifiers ()!);
    }

    // Test that the Text property is set correctly.
    [Fact]
    public void TextProperty ()
    {
        var view = new View { Text = "Hello World" };

        Assert.Equal ("Hello World", view.Text);
    }

    // Test view.UpdateTextFormatterText overridden in a subclass updates TextFormatter.Text
    [Fact]
    public void UpdateTextFormatterText_Overridden ()
    {
        var view = new TestView { Text = "Hello World" };

        Assert.Equal ("Hello World", view.Text);
        Assert.Equal (">Hello World<", view.TextFormatter.Text);
    }

    private class TestView : View
    {
        protected override void UpdateTextFormatterText () { TextFormatter.Text = $">{Text}<"; }
    }

    [Fact]
    public void TextDirection_Horizontal_Dims_Correct ()
    {
        // Initializes a view with a vertical direction
        var view = new View
        {
            Text = "01234",
            TextDirection = TextDirection.LeftRight_TopBottom,
            Width = Dim.Auto (DimAutoStyle.Text),
            Height = Dim.Auto (DimAutoStyle.Text)
        };
        Assert.True (view.NeedsLayout);
        view.Layout ();
        Assert.Equal (new (0, 0, 5, 1), view.Frame);
        Assert.Equal (new (0, 0, 5, 1), view.Viewport);

        view.BeginInit ();
        view.EndInit ();
        Assert.Equal (new (0, 0, 5, 1), view.Frame);
        Assert.Equal (new (0, 0, 5, 1), view.Viewport);
    }

    // BUGBUG: this is a temporary test that helped identify #3469 - It needs to be expanded upon (and renamed)
    [Fact]
    public void TextDirection_Horizontal_Dims_Correct_WidthAbsolute ()
    {
        var view = new View
        {
            Text = "01234",
            TextDirection = TextDirection.LeftRight_TopBottom,
            TextAlignment = Alignment.Center,
            Width = 10,
            Height = Dim.Auto (DimAutoStyle.Text)
        };
        view.BeginInit ();
        view.EndInit ();
        Assert.Equal (new (0, 0, 10, 1), view.Frame);
        Assert.Equal (new (0, 0, 10, 1), view.Viewport);

        Assert.Equal (new (10, 1), view.TextFormatter.ConstrainToSize);
    }

    [Fact]
    public void TextDirection_Vertical_Dims_Correct ()
    {
        // Initializes a view with a vertical direction
        var view = new View
        {
            TextDirection = TextDirection.TopBottom_LeftRight,
            Text = "01234",
            Width = Dim.Auto (DimAutoStyle.Text),
            Height = Dim.Auto (DimAutoStyle.Text)
        };
        view.Layout ();
        Assert.Equal (new (0, 0, 1, 5), view.Frame);
        Assert.Equal (new (0, 0, 1, 5), view.Viewport);
    }

    // Codex - GPT-6
    [Theory]
    [InlineData ("00000409", "en-US", false)]
    [InlineData ("00010401", "ar-SA", true)]
    [InlineData ("0000040d", "he-IL", true)]
    public void TextDirectionHelper_ParsesWindowsKeyboardLayoutLanguage (string layoutName, string expectedCulture, bool expectedRtl)
    {
        CultureInfo culture = Assert.IsType<CultureInfo> (TextDirectionHelper.ParseWindowsKeyboardLayoutCulture (layoutName));

        Assert.Equal (expectedCulture, culture.Name);
        Assert.Equal (expectedRtl, culture.TextInfo.IsRightToLeft);
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (null)]
    [InlineData ("")]
    [InlineData ("none")]
    [InlineData ("0000ZZZZ")]
    [InlineData ("100000409")]
    [InlineData ("0000FFFF")]
    public void TextDirectionHelper_RejectsUnavailableOrInvalidWindowsKeyboardLayout (string? layoutName)
    {
        Assert.Null (TextDirectionHelper.ParseWindowsKeyboardLayoutCulture (layoutName));
    }

    // Codex - GPT-6
    [Theory]
    [InlineData ("ar-SA", "en-US", true)]
    [InlineData ("en-US", "ar-SA", false)]
    public void TextDirectionHelper_InputCultureProviderTakesPrecedence (string inputCulture, string keyboardCulture, bool expectedRtl)
    {
        Func<CultureInfo?>? originalProvider = TextDirectionHelper.CurrentInputCultureProvider;
        Func<CultureInfo?>? originalKeyboardProvider = TextDirectionHelper.KeyboardLayoutCultureProvider;

        try
        {
            TextDirectionHelper.CurrentInputCultureProvider = () => CultureInfo.GetCultureInfo (inputCulture);
            TextDirectionHelper.KeyboardLayoutCultureProvider = () => CultureInfo.GetCultureInfo (keyboardCulture);

            Assert.Equal (expectedRtl ? TextDirection.RightLeft_TopBottom : TextDirection.LeftRight_TopBottom,
                          TextDirectionHelper.GetDefaultTextDirection ());
            Assert.Equal (expectedRtl, TextDirectionHelper.IsCurrentInputLocaleRightToLeft ());
        }
        finally
        {
            TextDirectionHelper.CurrentInputCultureProvider = originalProvider;
            TextDirectionHelper.KeyboardLayoutCultureProvider = originalKeyboardProvider;
        }
    }

    // Codex - GPT-6
    [Theory]
    [InlineData ("ar-SA", "en-US", "en-US", true, true)]
    [InlineData ("en-US", "he-IL", "en-US", true, true)]
    [InlineData ("en-US", "en-US", "ar-SA", true, false)]
    [InlineData ("en-US", "he-IL", null, false, true)]
    [InlineData ("ar-SA", "en-US", null, false, true)]
    [InlineData ("en-US", "en-US", null, false, false)]
    public void TextDirectionHelper_FallsBackToThreadCultures (
        string culture,
        string uiCulture,
        string? keyboardCulture,
        bool ignoreKeyboardLayout,
        bool expectedRtl
    )
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        Func<CultureInfo?>? originalProvider = TextDirectionHelper.CurrentInputCultureProvider;
        Func<CultureInfo?>? originalKeyboardProvider = TextDirectionHelper.KeyboardLayoutCultureProvider;
        CultureInfo? layout = keyboardCulture is null ? null : CultureInfo.GetCultureInfo (keyboardCulture);
        int keyboardReads = 0;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo (culture);
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo (uiCulture);
            TextDirectionHelper.CurrentInputCultureProvider = null;
            TextDirectionHelper.KeyboardLayoutCultureProvider = () =>
            {
                keyboardReads++;

                return layout;
            };

            Assert.Equal (expectedRtl ? TextDirection.RightLeft_TopBottom : TextDirection.LeftRight_TopBottom,
                          TextDirectionHelper.GetDefaultTextDirection (ignoreKeyboardLayout));
            Assert.Equal (ignoreKeyboardLayout ? 0 : 1, keyboardReads);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
            TextDirectionHelper.CurrentInputCultureProvider = originalProvider;
            TextDirectionHelper.KeyboardLayoutCultureProvider = originalKeyboardProvider;
        }
    }

    // Codex - GPT-6
    [Theory]
    [InlineData ("00010401", "en-US", TextDirection.RightLeft_TopBottom)]
    [InlineData ("00000409", "ar-SA", TextDirection.LeftRight_TopBottom)]
    [InlineData ("0000FFFF", "he-IL", TextDirection.RightLeft_TopBottom)]
    public void View_DefaultTextDirection_IsDerivedFromKeyboardLayout (string layoutName, string threadCulture, TextDirection expected)
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        Func<CultureInfo?>? originalCultureProvider = TextDirectionHelper.CurrentInputCultureProvider;
        Func<CultureInfo?>? originalKeyboardLayoutProvider = TextDirectionHelper.KeyboardLayoutCultureProvider;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo (threadCulture);
            CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture;
            TextDirectionHelper.CurrentInputCultureProvider = null;
            TextDirectionHelper.KeyboardLayoutCultureProvider = () => TextDirectionHelper.ParseWindowsKeyboardLayoutCulture (layoutName);

            using View view = new ();

            Assert.Equal (expected, view.TextDirection);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
            TextDirectionHelper.CurrentInputCultureProvider = originalCultureProvider;
            TextDirectionHelper.KeyboardLayoutCultureProvider = originalKeyboardLayoutProvider;
        }
    }

    // Codex - GPT-6
    [Theory]
    [InlineData ("00010401", " 123 !😀", TextDirection.RightLeft_TopBottom)]
    [InlineData ("00000409", " ١٢٣ !😀", TextDirection.LeftRight_TopBottom)]
    [InlineData ("00010401", "?! 123 e\u0301 שלום", TextDirection.LeftRight_TopBottom)]
    [InlineData ("00000409", "?! 123 שלום ABC", TextDirection.RightLeft_TopBottom)]
    public void View_AutomaticDirection_UsesFirstStrongCharacterAndKeyboardFallback (string layout, string text, TextDirection expected)
    {
        Func<CultureInfo?>? originalProvider = TextDirectionHelper.KeyboardLayoutCultureProvider;
        TextDirectionHelper.KeyboardLayoutCultureProvider = () => TextDirectionHelper.ParseWindowsKeyboardLayoutCulture (layout);

        try
        {
            using View view = new ();
            view.Text = text;
            Assert.Equal (expected, view.TextDirection);
            Assert.Equal (text, view.Text);

            view.Text = string.Empty;
            Assert.Equal (TextDirectionHelper.GetDefaultTextDirection (), view.TextDirection);

            view.TextDirection = TextDirection.RightLeft_TopBottom;
            view.Text = "English";
            Assert.Equal (TextDirection.RightLeft_TopBottom, view.TextDirection);
        }
        finally
        {
            TextDirectionHelper.KeyboardLayoutCultureProvider = originalProvider;
        }
    }
}
