using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using UnitTests;

namespace ViewsTests;

/// <summary>
///     Tests for <see cref="CharMap"/> command handling and IValue implementation.
/// </summary>
public class CharMapTests : TestDriverBase
{
    [Theory]
    [InlineData (0xFD50)]
    [InlineData (0x4E00)]
    [RequiresUnreferencedCode ("AOT")]
    [RequiresDynamicCode ("AOT")]
    public void Draw_SkipsPartialColumnBeforeVerticalScrollBar (int rowStart)
    {
        IDriver driver = CreateTestDriver (80, 25);
        driver.Clip = new Region (driver.Screen);
        using CharMap map = new ();
        map.Driver = driver;
        map.Width = 41;
        map.Height = 10;
        map.BeginInit ();
        map.EndInit ();
        map.LayoutSubViews ();
        // The map omits the UTF-16 surrogate rows.
        int visibleRow = (rowStart >= 0xE000 ? rowStart - 0x800 : rowStart) / 16;
        map.Viewport = map.Viewport with { Y = visibleRow };
        map.Draw ();

        Assert.True (map.VerticalScrollBar.Visible);
        Assert.Equal (40, map.Viewport.Width);
        Assert.Equal ("9", driver.Contents! [0, 36].Grapheme);
        Assert.Equal (" ", driver.Contents [0, 39].Grapheme);
        Assert.Equal (new Rune (rowStart + 9).ToString (), driver.Contents! [1, 36].Grapheme);
        Assert.Equal (" ", driver.Contents [1, 39].Grapheme);

        map.SelectedCodePoint = rowStart + 9;
        map.NewKeyDownEvent (Key.CursorRight);
        driver.Clip = new Region (driver.Screen);
        map.Draw ();

        Assert.Equal (1, map.Viewport.X);
        Assert.Equal ("a", driver.Contents [0, 38].Grapheme);
        Assert.Equal (new Rune (rowStart + 10).ToString (), driver.Contents [1, 38].Grapheme);
    }

    // Codex - GPT-6.1
    [Theory]
    [InlineData (0xD7FF, 0xD800, 0xE000)]
    [InlineData (0xE000, 0xDFFF, 0xD7FF)]
    [InlineData (0xD7F0, 0xDC00, 0xE000)]
    public void SelectedCodePoint_SkipsSurrogates (int initial, int requested, int expected)
    {
        using CharMap charMap = new () { SelectedCodePoint = initial };

        charMap.SelectedCodePoint = requested;

        Assert.Equal (expected, charMap.SelectedCodePoint);
        Assert.Equal (expected, charMap.Value.Value);
    }
    // Copilot
    [Fact]
    [RequiresUnreferencedCode ("AOT")]
    [RequiresDynamicCode ("AOT")]
    public void Constructor_Default_Does_Not_Preallocate_Visible_Row_Index ()
    {
        using (new CharMap ())
        { }

        GC.Collect ();
        GC.WaitForPendingFinalizers ();
        GC.Collect ();

        long before = GC.GetAllocatedBytesForCurrentThread ();
        using CharMap charMap = new ();
        long allocated = GC.GetAllocatedBytesForCurrentThread () - before;

        Assert.True (allocated < 1_000_000, $"Expected CharMap construction to allocate less than 1 MB, but allocated {allocated:N0} bytes.");

        int maxRow = UnicodeRange.Ranges.Max (r => r.End) / 16;
        int surrogateRowStart = 0xD800 / 16;
        int surrogateRowEnd = 0xDFFF / 16;
        int surrogateRows = Math.Min (maxRow, surrogateRowEnd) - surrogateRowStart + 1;
        int expectedContentHeight = maxRow + 1 - surrogateRows + 1;

        Assert.Equal (expectedContentHeight, charMap.GetContentHeight ());
    }

    // Copilot
    [Fact]
    [RequiresUnreferencedCode ("AOT")]
    [RequiresDynamicCode ("AOT")]
    public void ShowUnicodeCategory_Rebuilds_Filtered_Index_And_Can_Clear_Filter ()
    {
        using CharMap charMap = new () { SelectedCodePoint = 'a' };
        int defaultContentHeight = charMap.GetContentHeight ();

        charMap.ShowUnicodeCategory = UnicodeCategory.UppercaseLetter;

        Assert.True (charMap.GetContentHeight () < defaultContentHeight);
        Assert.Equal (UnicodeCategory.UppercaseLetter, CharUnicodeInfo.GetUnicodeCategory (charMap.SelectedCodePoint));

        charMap.ShowUnicodeCategory = null;

        Assert.Equal (defaultContentHeight, charMap.GetContentHeight ());
    }

    /// <summary>
    ///     Verifies that <see cref="CharMap.ValueChangedUntyped"/> is raised when <see cref="CharMap.SelectedCodePoint"/> changes.
    /// </summary>
    /// <remarks>
    ///     This test is expected to fail until CharMap is updated to invoke ValueChangedUntyped in the SelectedCodePoint setter,
    ///     following the pattern used in ListView.Selection.cs line 397.
    /// </remarks>
    [Fact]
    [RequiresUnreferencedCode ("AOT")]
    [RequiresDynamicCode ("AOT")]
    public void ValueChangedUntyped_Is_Raised_When_SelectedCodePoint_Changes ()
    {
        CharMap charMap = new () { SelectedCodePoint = 0x41 }; // 'A'
        var valueChangedUntypedCount = 0;
        object? oldValue = null;
        object? newValue = null;

        charMap.ValueChangedUntyped += (_, e) =>
                                       {
                                           valueChangedUntypedCount++;
                                           oldValue = e.OldValue;
                                           newValue = e.NewValue;
                                       };

        // Change the selected code point
        charMap.SelectedCodePoint = 0x42; // 'B'

        Assert.Equal (1, valueChangedUntypedCount);
        Assert.Equal (new Rune (0x41), oldValue);
        Assert.Equal (new Rune (0x42), newValue);

        charMap.Dispose ();
    }

    /// <summary>
    ///     Verifies that <see cref="CharMap.ValueChanged"/> and <see cref="CharMap.ValueChangedUntyped"/> are raised together.
    /// </summary>
    [Fact]
    [RequiresUnreferencedCode ("AOT")]
    [RequiresDynamicCode ("AOT")]
    public void ValueChanged_And_ValueChangedUntyped_Are_Both_Raised ()
    {
        CharMap charMap = new () { SelectedCodePoint = 0x30 }; // '0'
        var valueChangedCount = 0;
        var valueChangedUntypedCount = 0;

        charMap.ValueChanged += (_, _) => valueChangedCount++;
        charMap.ValueChangedUntyped += (_, _) => valueChangedUntypedCount++;

        // Change the selected code point
        charMap.SelectedCodePoint = 0x31; // '1'

        Assert.Equal (1, valueChangedCount);
        Assert.Equal (1, valueChangedUntypedCount);

        charMap.Dispose ();
    }

    /// <summary>
    ///     Verifies that <see cref="CharMap.ValueChangedUntyped"/> is not raised when value doesn't actually change.
    /// </summary>
    [Fact]
    [RequiresUnreferencedCode ("AOT")]
    [RequiresDynamicCode ("AOT")]
    public void ValueChangedUntyped_Is_Not_Raised_When_Value_Same ()
    {
        CharMap charMap = new () { SelectedCodePoint = 0x41 }; // 'A'
        var valueChangedUntypedCount = 0;

        charMap.ValueChangedUntyped += (_, _) => valueChangedUntypedCount++;

        // Set to same value
        charMap.SelectedCodePoint = 0x41; // 'A' again

        Assert.Equal (0, valueChangedUntypedCount);

        charMap.Dispose ();
    }

    /// <summary>
    ///     Verifies that multiple changes to SelectedCodePoint raise ValueChangedUntyped each time.
    /// </summary>
    [Fact]
    [RequiresUnreferencedCode ("AOT")]
    [RequiresDynamicCode ("AOT")]
    public void ValueChangedUntyped_Is_Raised_For_Each_Change ()
    {
        CharMap charMap = new () { SelectedCodePoint = 0x41 }; // 'A'
        var valueChangedUntypedCount = 0;

        charMap.ValueChangedUntyped += (_, _) => valueChangedUntypedCount++;

        charMap.SelectedCodePoint = 0x42; // 'B'
        charMap.SelectedCodePoint = 0x43; // 'C'
        charMap.SelectedCodePoint = 0x44; // 'D'

        Assert.Equal (3, valueChangedUntypedCount);

        charMap.Dispose ();
    }

    /// <summary>
    ///     Verifies that setting the <see cref="CharMap.Value"/> property (IValue&lt;Rune&gt;) also raises ValueChangedUntyped.
    /// </summary>
    [Fact]
    [RequiresUnreferencedCode ("AOT")]
    [RequiresDynamicCode ("AOT")]
    public void Value_Property_Change_Raises_ValueChangedUntyped ()
    {
        CharMap charMap = new () { Value = new Rune (0x41) }; // 'A'
        var valueChangedUntypedCount = 0;

        charMap.ValueChangedUntyped += (_, _) => valueChangedUntypedCount++;

        // Change via Value property
        charMap.Value = new Rune (0x42); // 'B'

        Assert.Equal (1, valueChangedUntypedCount);

        charMap.Dispose ();
    }

    /// <summary>
    ///     Verifies that drawing a <see cref="CharMap"/> with a ModifierSymbol code point (e.g. U+1F3FB, emoji skin tone
    ///     modifier) does not throw <see cref="InvalidOperationException"/>.
    /// </summary>
    [Fact]
    [RequiresUnreferencedCode ("AOT")]
    [RequiresDynamicCode ("AOT")]
    public void Draw_ModifierSymbol_CodePoint_Does_Not_Throw ()
    {
        // U+1F3FB is EMOJI MODIFIER FITZPATRICK TYPE-1-2, classified as UnicodeCategory.ModifierSymbol
        // with a column width of 0 (designed to combine with a preceding base emoji).
        const int modifierSymbolCodePoint = 0x1F3FB;

        IDriver driver = CreateTestDriver (80, 25);
        driver.Clip = new Region (driver.Screen);

        CharMap charMap = new ()
        {
            Driver = driver,
            X = 0,
            Y = 0,
            Width = 80,
            Height = 25,
            StartCodePoint = modifierSymbolCodePoint & ~0xF // row containing U+1F3FB
        };

        charMap.SelectedCodePoint = modifierSymbolCodePoint;

        charMap.BeginInit ();
        charMap.EndInit ();
        charMap.LayoutSubViews ();

        // This must not throw InvalidOperationException
        Exception? exception = Record.Exception (() => charMap.Draw ());
        Assert.Null (exception);

        charMap.Dispose ();
    }

    // Claude Code - Claude Opus 5.6
    [Theory]
    [InlineData (0x00, '\u2400')]
    [InlineData (0x09, '\u2409')]
    [InlineData (0x0A, '\u240A')]
    [InlineData (0x0D, '\u240D')]
    [InlineData (0x0F, '\u240F')]
    [InlineData (0x1F, '\u241F')]
    [InlineData (0x41, 'A')]
    public void GetDetailsTitle_Uses_Printable_Glyph (int codePoint, char glyph)
    {
        Assert.Equal ($"Some Name - {glyph} U+{codePoint:x5}", CharMap.GetDetailsTitle ("SOME NAME", codePoint));
    }

    // Claude Code - Claude Opus 5.6
    [Theory]
    [InlineData (0x00, UnicodeCategory.Control)]
    [InlineData (0x41, UnicodeCategory.UppercaseLetter)]
    [InlineData (0x35, UnicodeCategory.DecimalDigitNumber)]
    [InlineData (0x300, UnicodeCategory.NonSpacingMark)]
    [InlineData (0x1F600, UnicodeCategory.OtherSymbol)]
    public void GetDetailsCategory_Returns_Category_Of_CodePoint (int codePoint, UnicodeCategory expected)
    {
        Assert.Equal (expected, CharMap.GetDetailsCategory (codePoint));
    }

    // Claude Code - Claude Opus 5.6
    [Theory]
    [InlineData (null)]
    [InlineData ("")]
    public void GetDetailsTitle_Omits_Separator_When_Name_Is_Missing (string? name)
    {
        Assert.Equal ("A U+00041", CharMap.GetDetailsTitle (name, 0x41));
    }

    // Claude Code - Claude Opus 5.6
    [Fact]
    public void GetDetailsTitle_Is_Not_Truncated_In_Border_For_Any_Control_Character ()
    {
        IEnumerable<int> controls = Enumerable.Range (0, 0xA0).Where (cp => Rune.IsControl (new Rune (cp)));

        foreach (int codePoint in controls)
        {
            IDriver driver = CreateTestDriver (40, 3);
            driver.Clip = new Region (driver.Screen);

            using View view = new ()
            {
                Driver = driver,
                Width = 40,
                Height = 3,
                BorderStyle = LineStyle.Single,
                Title = CharMap.GetDetailsTitle ("NAME", codePoint)
            };

            view.BeginInit ();
            view.EndInit ();
            view.Layout ();
            view.Draw ();

            Assert.Contains ($"┤Name - {new Rune (codePoint).MakePrintable ()} U+{codePoint:x5}├", driver.ToString ());
        }
    }
}
