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
        int runStart = 0;
        int neutralEnd = 0;
        bool neutralIsRtl = reverse;
        bool runIsRtl = reverse;

        // Place runs in base direction and reverse each run that flows against it.
        for (int index = 0; index < count; index++)
        {
            bool? direction = GetDirection (graphemes [start + index]);

            if (direction is null && index >= neutralEnd)
            {
                neutralEnd = index + 1;
                bool? nextDirection = null;

                while (neutralEnd < count && (nextDirection = GetDirection (graphemes [start + neutralEnd])) is null)
                {
                    neutralEnd++;
                }

                // Neutrals between matching directions join the run. At a boundary they follow the base direction.
                neutralIsRtl = nextDirection == runIsRtl ? runIsRtl : reverse;
            }

            bool isRtl = direction ?? neutralIsRtl;

            if (isRtl != runIsRtl)
            {
                if (runIsRtl != reverse)
                {
                    Array.Reverse (visual, reverse ? count - index : runStart, index - runStart);
                }

                runStart = index;
                runIsRtl = isRtl;
            }

            visual [reverse ? count - 1 - index : index] = (start + index, isRtl);
        }

        if (runIsRtl != reverse)
        {
            Array.Reverse (visual, reverse ? 0 : runStart, count - runStart);
        }

        return visual;
    }

    private static bool? GetDirection (string grapheme)
    {
        foreach (Rune rune in grapheme.EnumerateRunes ())
        {
            if (IsRightToLeft (rune))
            {
                return true;
            }

            UnicodeCategory category = Rune.GetUnicodeCategory (rune);

            if (UnicodeLeftToRight.Contains (rune) || category is UnicodeCategory.DecimalDigitNumber or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber)
            {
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
