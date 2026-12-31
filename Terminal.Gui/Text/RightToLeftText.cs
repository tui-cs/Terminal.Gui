using System.Globalization;

namespace Terminal.Gui.Text;

/// <summary>Orders directional runs along the text axis.</summary>
internal static class RightToLeftText
{
    internal static bool IsReverseDirection (TextDirection direction) =>
        direction is TextDirection.RightLeft_TopBottom or TextDirection.RightLeft_BottomTop
                     or TextDirection.BottomTop_LeftRight or TextDirection.BottomTop_RightLeft;

    internal static TextDirection GetAutomaticDirection (string? text, TextDirection fallback)
    {
        foreach (Rune rune in (text ?? string.Empty).EnumerateRunes ())
        {
            if (IsRightToLeft (rune))
            {
                return TextDirection.RightLeft_TopBottom;
            }

            if (UnicodeLeftToRight.Contains (rune))
            {
                return TextDirection.LeftRight_TopBottom;
            }
        }

        return fallback;
    }

    internal static bool ContainsRightToLeftText (string text)
    {
        foreach (Rune rune in text.EnumerateRunes ())
        {
            if (IsRightToLeft (rune))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Orders one line for display. The first strong character of <paramref name="source"/> sets its direction.
    /// </summary>
    /// <param name="line">The line in stored order.</param>
    /// <param name="source">The whole text that the line was split from.</param>
    internal static string ToVisualOrder (string line, string source)
    {
        bool reverse = IsReverseDirection (GetAutomaticDirection (source, TextDirection.LeftRight_TopBottom));

        // A line without right-to-left letters can still change order when the rest of its text is right-to-left.
        if (!reverse && !ContainsRightToLeftText (line))
        {
            return line;
        }

        return Reorder (line, reverse, -1, out _);
    }

    internal static string Reorder (string text, bool reverse, int logicalHotKeyPosition, out int visualHotKeyPosition)
    {
        List<string> graphemes = [.. GraphemeHelper.GetGraphemes (text)];
        (int Index, bool RightToLeft) [] order = GetVisualOrder (graphemes, 0, graphemes.Count, reverse);
        visualHotKeyPosition = logicalHotKeyPosition < 0 ? -1 : Array.FindIndex (order, entry => entry.Index == logicalHotKeyPosition);

        return string.Concat (order.Select (entry => graphemes [entry.Index]));
    }

    internal static (int Index, bool RightToLeft) [] GetVisualOrder (IReadOnlyList<string> graphemes, int start, int count, bool reverse)
    {
        (int Index, bool RightToLeft) [] visual = new (int, bool) [count];
        byte baseLevel = reverse ? (byte)1 : (byte)0;
        byte [] levels = new byte [count];
        bool precedingStrongRtl = reverse;
        bool precedingContextRtl = reverse;
        int neutralStart = 0;

        for (int index = 0; index < count; index++)
        {
            int logicalIndex = start + index;
            bool? direction = GetDirection (graphemes [logicalIndex], out bool number);

            if (direction is null && index > 0 && index < count - 1
                && IsNumericSeparator (graphemes [logicalIndex], graphemes [logicalIndex - 1], graphemes [logicalIndex + 1]))
            {
                direction = false;
                number = true;
            }

            if (direction is null)
            {
                continue;
            }

            // A number in RTL context keeps its own reading order, but joins that context for surrounding neutrals.
            bool contextRtl = number ? precedingStrongRtl : direction.Value;
            ResolveNeutrals (neutralStart, index, precedingContextRtl == contextRtl ? contextRtl : reverse);
            levels [index] = direction.Value ? (byte)1 : contextRtl || reverse ? (byte)2 : (byte)0;
            visual [index] = (start + index, direction.Value);
            neutralStart = index + 1;
            precedingContextRtl = contextRtl;

            if (!number)
            {
                precedingStrongRtl = direction.Value;
            }
        }

        ResolveNeutrals (neutralStart, count, reverse);

        // Reverse from the highest level down so an embedded number keeps its left-to-right order.
        for (byte level = 2; level > 0; level--)
        {
            int runStart = 0;

            for (int index = 0; index <= count; index++)
            {
                if (index < count && levels [index] >= level)
                {
                    continue;
                }

                Array.Reverse (visual, runStart, index - runStart);
                runStart = index + 1;
            }
        }

        return visual;

        void ResolveNeutrals (int first, int end, bool rightToLeft)
        {
            byte level = rightToLeft ? (byte)1 : (byte)(baseLevel * 2);

            for (int index = first; index < end; index++)
            {
                levels [index] = level;
                visual [index] = (start + index, rightToLeft);
            }
        }
    }

    // Keep decimal and grouping punctuation inside a run of matching decimal digits.
    private static bool IsNumericSeparator (string separator, string before, string after) =>
        separator is "." or "," or "\u066B" or "\u066C"
        && Rune.TryGetRuneAt (before, 0, out Rune left)
        && Rune.TryGetRuneAt (after, 0, out Rune right)
        && Rune.GetUnicodeCategory (left) == UnicodeCategory.DecimalDigitNumber
        && Rune.GetUnicodeCategory (right) == UnicodeCategory.DecimalDigitNumber
        && left.Value - (int)Rune.GetNumericValue (left) == right.Value - (int)Rune.GetNumericValue (right);

    private static bool? GetDirection (string grapheme, out bool number)
    {
        number = false;

        foreach (Rune rune in grapheme.EnumerateRunes ())
        {
            if (IsRightToLeft (rune))
            {
                return true;
            }

            if (UnicodeLeftToRight.Contains (rune))
            {
                return false;
            }

            UnicodeCategory category = Rune.GetUnicodeCategory (rune);

            if (category is UnicodeCategory.DecimalDigitNumber or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber)
            {
                number = true;

                return false;
            }
        }

        return null;
    }

    // Unicode 15.1 Bidi_Class R and AL, including the default classes for unassigned code points.
    private static bool IsRightToLeft (Rune rune) =>
        rune.Value is 0x590
            or 0x5BE
            or 0x5C0
            or 0x5C3
            or 0x5C6
            or >= 0x5C8 and <= 0x5FF
            or 0x608
            or 0x60B
            or 0x60D
            or >= 0x61B and <= 0x64A
            or >= 0x66D and <= 0x66F
            or >= 0x671 and <= 0x6D5
            or >= 0x6E5 and <= 0x6E6
            or >= 0x6EE and <= 0x6EF
            or >= 0x6FA and <= 0x710
            or >= 0x712 and <= 0x72F
            or >= 0x74B and <= 0x7A5
            or >= 0x7B1 and <= 0x7EA
            or >= 0x7F4 and <= 0x7F5
            or >= 0x7FA and <= 0x7FC
            or >= 0x7FE and <= 0x815
            or 0x81A
            or 0x824
            or 0x828
            or >= 0x82E and <= 0x858
            or >= 0x85C and <= 0x88F
            or >= 0x892 and <= 0x897
            or >= 0x8A0 and <= 0x8C9
            or 0x200F
            or 0xFB1D
            or >= 0xFB1F and <= 0xFB28
            or >= 0xFB2A and <= 0xFD3D
            or >= 0xFD50 and <= 0xFDCE
            or >= 0xFDF0 and <= 0xFDFC
            or >= 0xFE70 and <= 0xFEFE
            or >= 0x10800 and <= 0x1091E
            or >= 0x10920 and <= 0x10A00
            or 0x10A04
            or >= 0x10A07 and <= 0x10A0B
            or >= 0x10A10 and <= 0x10A37
            or >= 0x10A3B and <= 0x10A3E
            or >= 0x10A40 and <= 0x10AE4
            or >= 0x10AE7 and <= 0x10B38
            or >= 0x10B40 and <= 0x10D23
            or >= 0x10D28 and <= 0x10D2F
            or >= 0x10D3A and <= 0x10E5F
            or >= 0x10E7F and <= 0x10EAA
            or >= 0x10EAD and <= 0x10EFC
            or >= 0x10F00 and <= 0x10F45
            or >= 0x10F51 and <= 0x10F81
            or >= 0x10F86 and <= 0x10FFF
            or >= 0x1E800 and <= 0x1E8CF
            or >= 0x1E8D7 and <= 0x1E943
            or >= 0x1E94B and <= 0x1EEEF
            or >= 0x1EEF2 and <= 0x1EFFF;
}
