namespace Terminal.Gui.Text;

/// <summary>Specifies the direction within a line and the order of its rows or columns.</summary>
/// <remarks>
///     <para>The first part of each value names the direction within a line. The second part names the order of the lines.</para>
///     <para>
///         A View arranges directional runs when its text uses automatic direction or a reverse text axis.
///         A standalone <see cref="TextFormatter"/> interprets reverse text axes as grapheme reversal.
///     </para>
/// </remarks>
public enum TextDirection
{
    /// <summary>Horizontal text with a left-to-right direction and top-to-bottom row order.</summary>
    LeftRight_TopBottom,

    /// <summary>Vertical text with a top-to-bottom direction and left-to-right column order.</summary>
    TopBottom_LeftRight,

    /// <summary>Horizontal text with a right-to-left direction and top-to-bottom row order.</summary>
    RightLeft_TopBottom,

    /// <summary>Vertical text with a top-to-bottom direction and right-to-left column order.</summary>
    TopBottom_RightLeft,

    /// <summary>Horizontal text with a left-to-right direction and bottom-to-top row order.</summary>
    LeftRight_BottomTop,

    /// <summary>Vertical text with a bottom-to-top direction and left-to-right column order.</summary>
    BottomTop_LeftRight,

    /// <summary>Horizontal text with a right-to-left direction and bottom-to-top row order.</summary>
    RightLeft_BottomTop,

    /// <summary>Vertical text with a bottom-to-top direction and right-to-left column order.</summary>
    BottomTop_RightLeft
}
