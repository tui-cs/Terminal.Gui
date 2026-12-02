namespace Terminal.Gui.Views;

public partial class ListView
{
    /// <summary>
    ///     Gets or sets whether the vertical mouse wheel and scrollbar scroll by rendered line.
    ///     The default is <see langword="true"/>. Set to <see langword="false"/> to scroll by item.
    /// </summary>
    /// <remarks>
    ///     Scrolling leaves selection and marks unchanged. For multi-line content, <see cref="View.Viewport"/> Y
    ///     uses line offsets when this property is enabled and item indices when it is disabled.
    /// </remarks>
    public bool ScrollByLine
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            int item = TopItem;
            field = value;
            UpdateContentSize ();
            ScrollToItem (item);
            SetNeedsDraw ();
        }
    } = true;

    private int []? _itemLineStarts;

    private bool UsesLineScrolling =>
        ScrollByLine && Source is { Count: > 0 } && (ItemAutoHeight || ItemHeight > 1 || LeadingHeaderRows > 0 || TrailingFooterRows > 0);

    private int TopItem => UsesLineScrolling ? GetItemAtLine (Math.Max (0, Viewport.Y)) : Viewport.Y;

    private int TopRowOffset => UsesLineScrolling ? Math.Max (0, Viewport.Y - GetItemLineStart (TopItem)) : 0;

    private int SkippedHeaderRows => TopItem == 0 ? Math.Min (LeadingHeaderRows, TopRowOffset) : 0;

    private int SkippedItemRows => Math.Max (0, TopRowOffset - SkippedHeaderRows);

    private void ScrollToItem (int item) =>
        Viewport = Viewport with { Y = UsesLineScrolling ? GetItemLineStart (item) : item };

    private int GetLineContentHeight () =>
        GetItemLineStart (Source!.Count) + PinnedHeaderRows + PinnedFooterRows + TrailingFooterRows;

    private int GetItemLineStart (int item)
    {
        if (item <= 0)
        {
            return 0;
        }

        int index = Math.Min (item, Source!.Count);

        return ItemAutoHeight ? GetItemLineStarts () [index] : LeadingHeaderRows + index * ItemHeight;
    }

    private int GetItemAtLine (int line)
    {
        if (!ItemAutoHeight)
        {
            return Math.Min (Source!.Count, Math.Max (0, line - LeadingHeaderRows) / ItemHeight);
        }

        int index = Array.BinarySearch (GetItemLineStarts (), line);

        return index >= 0 ? index : ~index - 1;
    }

    private int [] GetItemLineStarts ()
    {
        if (_itemLineStarts is { } cached && cached.Length == Source!.Count + 1)
        {
            return cached;
        }

        PrepareItemHeights ();
        int [] starts = new int [Source!.Count + 1];
        int line = LeadingHeaderRows;

        for (int item = 0; item < Source.Count; item++)
        {
            line += RowsForItem (item);
            starts [item + 1] = line;
        }

        return _itemLineStarts = starts;
    }
}
