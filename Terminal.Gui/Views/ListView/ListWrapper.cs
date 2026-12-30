using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Terminal.Gui.Views;

/// <summary>
///     Provides a default implementation of <see cref="IListDataSource"/> that renders <see cref="ListView"/> items
///     using <see cref="object.ToString()"/>.
/// </summary>
/// <typeparam name="T">
///     The item type. Its public properties are preserved when an app is trimmed or published with Native AOT, so
///     <see cref="ListView.ColumnHeader.MemberName"/> can read them.
/// </typeparam>
public class ListWrapper<[DynamicallyAccessedMembers (DynamicallyAccessedMemberTypes.PublicProperties)] T> : IListDataSource, IListViewLayout, IListViewSortable
{
    /// <summary>
    ///     Creates a new instance of <see cref="ListWrapper{T}"/> that wraps the specified
    ///     <see cref="ObservableCollection{T}"/>.
    /// </summary>
    /// <param name="source"></param>
    public ListWrapper (ObservableCollection<T>? source)
    {
        if (source is null)
        {
            return;
        }
        _count = source.Count;
        _marks = new BitArray (_count);
        _source = source;
        _source.CollectionChanged += Source_CollectionChanged;
        RebuildDisplayOrder ();
        MaxItemLength = GetMaxLengthItem ();
    }

    private int _widestItemLength;

    private readonly ObservableCollection<T>? _source;
    private int _count;
    private BitArray? _marks;
    private int [] _displayOrder = [];
    private int [] _previousDisplayOrder = [];
    private int [] _previousToCurrentSourceIndex = [];
    private bool _hasSuspendedChanges;
    private List<T> _sourceItems = [];
    private List<T> _previousSourceItems = [];
    private int _sortColumn = -1;
    private bool _sortDescending;
    private ListView? _listView;

    /// <inheritdoc/>
    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    /// <inheritdoc/>
    public int Count => _source?.Count ?? 0;

    /// <inheritdoc/>
    public int MaxItemLength { get; private set; }

    /// <inheritdoc/>
    public bool IsSorted => _sortColumn >= 0;

    /// <inheritdoc/>
    public bool SuspendCollectionChangedEvent
    {
        get;
        set
        {
            if (field == value)
            {
                return;
            }

            field = value;

            if (!field && _hasSuspendedChanges)
            {
                _hasSuspendedChanges = false;
                CollectionChanged?.Invoke (_source, new (NotifyCollectionChangedAction.Reset));
            }
        }
    }

    void IListViewLayout.InvalidateColumnWidths () => _measuredCellWidths.Clear ();

    /// <inheritdoc/>
    public void PrepareRender (ListView listView, int width)
    {
        _listView = listView;
        width = Math.Max (width, 0);

        if (listView.ColumnHeaders is not { Count: > 0 })
        {
            int footerWidth = listView.GetUnwrappedBandWidth (null, 0);

            if (!listView.ItemAutoHeight && listView.ItemHeight <= 1)
            {
                // One row and no wrap. Restore the widest item so a previous auto-height pass
                // does not leave the content clamped to the viewport.
                MaxItemLength = Math.Max (_widestItemLength, footerWidth);

                return;
            }

            // Wrapped lines stay inside the viewport, so the content is not wider than that.
            if (listView.ItemAutoHeight)
            {
                if (width > 0)
                {
                    MaxItemLength = Math.Max (width, footerWidth);
                }

                return;
            }
        }

        MeasureColumns (listView, width);
    }

    /// <inheritdoc/>
    public int MeasureItemHeight (ListView listView, int item)
    {
        if (_source is null || item < 0 || item >= _source.Count)
        {
            return 1;
        }

        int available = Math.Max (0, listView.Viewport.Width - (listView.ShowMarks ? 2 : 0));

        if (listView.ColumnHeaders is not { Count: > 0 })
        {
            object? value = _source [GetSourceIndex (item)];
            string text = value as string ?? value?.ToString () ?? string.Empty;

            return LineCount (text, available);
        }

        if (_columnWidths.Length == 0)
        {
            MeasureColumns (listView, available);
        }

        return ColumnLineCount (listView, _source [GetSourceIndex (item)]);
    }

    /// <inheritdoc/>
    public void Render (ListView container, bool marked, int item, int col, int line, int width, int viewportX = 0)
    {
        if (!container.ItemAutoHeight && container.ItemHeight <= 1 && container.ColumnHeaders is not { Count: > 0 })
        {
            container.Move (Math.Max (col - viewportX, 0), line);

            if (_source is null)
            {
                return;
            }

            object? value = _source [GetSourceIndex (item)];
            string text = NewlineLine (value?.ToString () ?? string.Empty, 0);

            if (container.ItemsHorizontalAlignment != Alignment.Start)
            {
                text = Align (text, Math.Max (width, MaxItemLength), container.ItemsHorizontalAlignment);
            }
            else
            {
                text = RightToLeftText.ToVisualOrder (text, text);
            }

            ListView.DrawClippedListText (container, text, width, viewportX);

            return;
        }

        RenderMultiLine (container, item, col, line, width, viewportX);
    }

    /// <inheritdoc/>
    public bool IsMarked (int item)
    {
        int sourceIndex = GetSourceIndex (item);

        if (sourceIndex >= 0 && sourceIndex < _count)
        {
            return _marks! [sourceIndex];
        }

        return false;
    }

    /// <inheritdoc/>
    public void SetMark (int item, bool value)
    {
        int sourceIndex = GetSourceIndex (item);

        if (sourceIndex >= 0 && sourceIndex < _count)
        {
            _marks! [sourceIndex] = value;
        }
    }

    /// <inheritdoc/>
    public IList ToList ()
    {
        if (_source is null)
        {
            List<T> empty = [];

            return empty;
        }

        List<T> items = [];

        foreach (int sourceIndex in _displayOrder)
        {
            items.Add (_source [sourceIndex]);
        }

        return items;
    }

    /// <summary>Clears the active sort and restores source order.</summary>
    public void ClearSort ()
    {
        if (IsSorted)
        {
            ClearSort (null);
        }
    }

    int? IListViewSortable.ClearSort (int? selectedItem) => ClearSort (selectedItem);

    private int? ClearSort (int? selectedItem)
    {
        int sourceIndex = GetSourceIndexBeforeCollectionChanges (selectedItem ?? -1);
        RememberDisplayOrder ();
        _sortColumn = -1;
        RebuildDisplayOrder ();

        return sourceIndex < 0 ? null : sourceIndex;
    }

    int IListViewSortable.GetSourceIndex (int displayIndex) => GetSourceIndex (displayIndex);

    int IListViewSortable.GetDisplayIndex (int sourceIndex) => Array.IndexOf (_displayOrder, sourceIndex);

    object? IListViewSortable.GetPreviousItem (int displayIndex) =>
        displayIndex >= 0 && displayIndex < _previousDisplayOrder.Length
            ? _previousSourceItems [_previousDisplayOrder [displayIndex]]
            : null;

    /// <inheritdoc/>
    public int? RestoreSelection (int? selectedItem)
    {
        if (selectedItem is null || selectedItem < 0 || selectedItem >= _previousDisplayOrder.Length)
        {
            return selectedItem;
        }

        int sourceIndex = GetRemappedSourceIndex (selectedItem.Value);
        int displayIndex = Array.IndexOf (_displayOrder, sourceIndex);

        return displayIndex < 0 ? null : displayIndex;
    }

    /// <inheritdoc/>
    public int? SortHeaderAt (ListView listView, int x, int? selectedItem)
    {
        int column = HeaderColumnAt (listView, x);

        if (column < 0)
        {
            return _hasSuspendedChanges ? RestoreSelection (selectedItem) : selectedItem;
        }

        int sourceIndex = GetSourceIndexBeforeCollectionChanges (selectedItem ?? -1);
        RememberDisplayOrder ();
        _sortDescending = _sortColumn == column && !_sortDescending;
        _sortColumn = column;
        RebuildDisplayOrder (listView);

        return sourceIndex < 0 ? null : Array.IndexOf (_displayOrder, sourceIndex);
    }

    /// <inheritdoc/>
    /// <remarks>
    ///     The default implementation returns <see langword="false"/>, which causes <see cref="ListView"/> to use its
    ///     built-in mark rendering. Override this method in a derived class to provide custom mark rendering.
    /// </remarks>
    public virtual bool RenderMark (ListView listView, int item, int row, bool isMarked, bool allowsMultiple) => false;

    /// <inheritdoc/>
    public void Dispose ()
    {
        if (_source is { })
        {
            _source.CollectionChanged -= Source_CollectionChanged;
        }
    }

    /// <summary>
    ///     INTERNAL: Searches the underlying collection for the first string element that starts with the specified search
    ///     value,
    ///     using a case-insensitive comparison.
    /// </summary>
    /// <remarks>
    ///     The comparison is performed in a case-insensitive manner using invariant culture rules. Only
    ///     elements of type string are considered; other types in the collection are ignored.
    /// </remarks>
    /// <param name="search">
    ///     The string value to compare against the start of each string element in the collection. Cannot be
    ///     null.
    /// </param>
    /// <returns>
    ///     The zero-based index of the first matching string element if found; otherwise, -1 if no match is found or the
    ///     collection is empty.
    /// </returns>
    internal int StartsWith (string search)
    {
        if (_source is null || _source?.Count == 0)
        {
            return -1;
        }

        for (var i = 0; i < _source!.Count; i++)
        {
            object? t = _source [i];

            if (t is string u)
            {
                if (u.ToUpper ().StartsWith (search.ToUpperInvariant (), StringComparison.Ordinal))
                {
                    return i;
                }
            }
            else if (t is string s && s.StartsWith (search, StringComparison.InvariantCultureIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private void RemapMarks (NotifyCollectionChangedEventArgs change)
    {
        if (_source is null || _marks is null)
        {
            return;
        }

        BitArray marks = new (_source.Count);

        for (int previousIndex = 0; previousIndex < _marks.Length; previousIndex++)
        {
            int index = RemapSourceIndex (previousIndex, change);

            if (index >= 0)
            {
                marks [index] = _marks [previousIndex];
            }
        }

        _count = _source.Count;
        _marks = marks;
        MaxItemLength = GetMaxLengthItem ();
    }

    private static int RemapSourceIndex (int index, NotifyCollectionChangedEventArgs change)
    {
        if (index < 0 || change.Action == NotifyCollectionChangedAction.Reset)
        {
            return -1;
        }

        int oldStart = change.OldStartingIndex;
        int oldCount = change.OldItems?.Count ?? 0;
        int newStart = change.NewStartingIndex;
        int newCount = change.NewItems?.Count ?? 0;

        if (oldStart >= 0 && index >= oldStart)
        {
            if (index < oldStart + oldCount)
            {
                return change.Action == NotifyCollectionChangedAction.Move ? newStart + index - oldStart : -1;
            }

            index -= oldCount;
        }

        return newStart >= 0 && index >= newStart ? index + newCount : index;
    }

    private int GetMaxLengthItem ()
    {
        if (_source is null || _source.Count == 0)
        {
            _widestItemLength = 0;

            return 0;
        }

        var maxLength = 0;

        for (var i = 0; i < _source!.Count; i++)
        {
            object? t = _source [i];

            if (t is null)
            {
                continue;
            }

            int l = t is string s ? s.GetColumns () : t.ToString ()!.GetColumns ();

            if (l > maxLength)
            {
                maxLength = l;
            }
        }

        _widestItemLength = maxLength;

        return maxLength;
    }

    private readonly Dictionary<int, (int Height, bool AutoHeight, string? Member, Type? Type, string? Format, CultureInfo Culture, int Width)>
        _measuredCellWidths = [];

    private int [] _columnStarts = [];
    private int [] _columnWidths = [];

    /// <summary>
    ///     Clips <paramref name="text"/> to <paramref name="width"/>, puts right-to-left runs in display order, and pads the
    ///     result. Do not align the same text twice, because that would reorder it again.
    /// </summary>
    /// <param name="text">One line in stored order.</param>
    /// <param name="width">The number of columns to fill.</param>
    /// <param name="alignment">The horizontal alignment.</param>
    /// <param name="source">
    ///     The whole text that a wrapped line comes from, which sets the line's direction. If <see langword="null"/>,
    ///     <paramref name="text"/> sets it.
    /// </param>
    internal static string Align (string? text, int width, Alignment alignment, string? source = null)
    {
        if (width <= 0)
        {
            return string.Empty;
        }

        text ??= string.Empty;
        source ??= text;

        if (alignment == Alignment.Fill)
        {
            // Justify expands spaces between words, but a single word stays short. The cell must still
            // occupy exactly width columns so the next column starts at its own boundary.
            string filled = TextFormatter.ClipAndJustify (text, width, true);

            if (filled.GetColumns () > width)
            {
                filled = TextFormatter.ClipAndJustify (filled, width, false);
            }

            int missing = Math.Max (0, width - filled.GetColumns ());

            return RightToLeftText.ToVisualOrder (filled, source) + new string (' ', missing);
        }

        string clipped = text.GetColumns () > width
                             ? TextFormatter.ClipAndJustify (text, width, false)
                             : text;
        int pad = Math.Max (0, width - clipped.GetColumns ());
        clipped = RightToLeftText.ToVisualOrder (clipped, source);

        if (alignment == Alignment.End)
        {
            return new string (' ', pad) + clipped;
        }

        if (alignment == Alignment.Center)
        {
            int left = pad / 2;

            return new string (' ', left) + clipped + new string (' ', pad - left);
        }

        return clipped + new string (' ', pad);
    }

    private string BuildRowText (ListView listView, object? value, int row, bool header, int width, int itemHeight)
    {
        int columnCount = ColumnCount (listView);

        if (listView.ColumnHeaders is not { Count: > 0 } || _columnWidths.Length == 0)
        {
            if (header)
            {
                return " ";
            }

            if (!listView.ItemAutoHeight && listView.ItemHeight <= 1)
            {
                return Align (CellLine (listView, value, 0, row), width, listView.ItemsHorizontalAlignment);
            }

            string text = value as string ?? value?.ToString () ?? string.Empty;

            // Newlines start a new row. A line wider than the column wraps onto the rows that remain.

            return Align (
                          AlignedWrappedLine (text, width, row, itemHeight, listView.ItemsVerticalAlignment),
                          width,
                          listView.ItemsHorizontalAlignment,
                          text);
        }

        StringBuilder builder = new ();
        int margin = Math.Max (0, listView.ColumnMargin);

        for (int c = 0; c < columnCount && c < _columnWidths.Length; c++)
        {
            if (c < _columnStarts.Length && _columnStarts [c] < 0)
            {
                continue;
            }

            int columnWidth = _columnWidths [c];
            int gap = c < columnCount - 1 ? margin : 0;
            int contentWidth = Math.Max (0, columnWidth - gap);
            ListView.ColumnHeader? columnHeader = HeaderAt (listView, c);
            builder.Append (
                            header
                                ? HeaderLine (listView, columnHeader, c, row, contentWidth)
                                : CellText (listView, value, c, row, contentWidth, itemHeight));

            if (gap > 0)
            {
                builder.Append (new string (' ', gap));
            }
        }

        return builder.ToString ();
    }

    /// <summary>The newline segment at <paramref name="line"/>, or empty when the item has fewer lines.</summary>
    private static string NewlineLine (string? text, int line)
    {
        if (string.IsNullOrEmpty (text) || line < 0)
        {
            return string.Empty;
        }

        List<string> lines = TextFormatter.SplitNewLine (text);

        if (line >= lines.Count)
        {
            return string.Empty;
        }

        return lines [line];
    }

    /// <summary>
    ///     One wrapped row of <paramref name="text"/> after <paramref name="verticalAlignment"/>. Newlines stay hard
    ///     breaks. A line wider than <paramref name="width"/> continues on the following rows.
    /// </summary>
    private static string AlignedWrappedLine (string? text, int width, int row, int height, Alignment verticalAlignment)
    {
        if (width <= 0 || row < 0 || height <= 0)
        {
            return string.Empty;
        }

        List<string> lines = WrapLines (text, width);
        int index = ContentLineIndex (lines.Count, height, row, verticalAlignment);

        if (index < 0 || index >= lines.Count)
        {
            return string.Empty;
        }

        return lines [index];
    }

    /// <summary>
    ///     One header row. A height greater than one wraps a line that is wider than <paramref name="width"/>. A height of
    ///     one keeps the first line.
    /// </summary>
    internal static string HeaderTextLine (string? text, int row, int height, int width, Alignment verticalAlignment, bool wrapText)
    {
        if (wrapText && height > 1 && width > 0)
        {
            return AlignedWrappedLine (text, width, row, height, verticalAlignment);
        }

        return PlainLine (text, row, height, verticalAlignment);
    }

    /// <summary>
    ///     One hard-broken row of <paramref name="text"/> after <paramref name="verticalAlignment"/>. Newlines split the
    ///     text. A height of one keeps the first line.
    /// </summary>
    internal static string PlainLine (string? text, int row, int height, Alignment verticalAlignment)
    {
        if (row < 0 || height <= 0)
        {
            return string.Empty;
        }

        List<string> lines = TextFormatter.SplitNewLine (text ?? string.Empty);

        if (lines.Count == 0)
        {
            return string.Empty;
        }

        if (height <= 1)
        {
            if (row > 0)
            {
                return string.Empty;
            }

            return lines [0];
        }

        int index = ContentLineIndex (lines.Count, height, row, verticalAlignment);

        if (index < 0 || index >= lines.Count)
        {
            return string.Empty;
        }

        return lines [index];
    }

    private static List<string> WrapLines (string? text, int width)
    {
        text ??= string.Empty;
        List<string> lines = [];

        foreach (string paragraph in TextFormatter.SplitNewLine (text))
        {
            if (paragraph.GetColumns () <= width)
            {
                lines.Add (paragraph);

                continue;
            }

            lines.AddRange (TextFormatter.Format (paragraph, width, justify: false, wordWrap: true));
        }

        return lines;
    }

    /// <summary>Maps a row inside an item to a content line, or -1 when that row is padding.</summary>
    private static int ContentLineIndex (int lineCount, int height, int row, Alignment alignment)
    {
        if (row < 0 || row >= height || lineCount <= 0)
        {
            return -1;
        }

        if (alignment == Alignment.End)
        {
            int index = row - (height - lineCount);

            if (index < 0 || index >= lineCount)
            {
                return -1;
            }

            return index;
        }

        if (alignment == Alignment.Center && lineCount <= height)
        {
            int index = row - ((height - lineCount) / 2);

            if (index < 0 || index >= lineCount)
            {
                return -1;
            }

            return index;
        }

        if (alignment == Alignment.Fill && lineCount > 1 && lineCount <= height)
        {
            return FilledLineIndex (lineCount, height, row);
        }

        if (row >= lineCount)
        {
            return -1;
        }

        return row;
    }

    /// <summary>
    ///     Spreads <paramref name="lineCount"/> lines across <paramref name="height"/> rows. Extra rows sit between the
    ///     lines, and any remainder goes to the later gaps.
    /// </summary>
    private static int FilledLineIndex (int lineCount, int height, int row)
    {
        int extra = height - lineCount;
        int gaps = lineCount - 1;
        int baseGap = extra / gaps;
        int remainder = extra % gaps;
        int cursor = 0;

        for (int i = 0; i < lineCount; i++)
        {
            if (cursor == row)
            {
                return i;
            }

            if (i == lineCount - 1)
            {
                break;
            }

            int gap = baseGap;

            if (i >= gaps - remainder)
            {
                gap++;
            }

            cursor += 1 + gap;
        }

        return -1;
    }

    /// <summary>
    ///     Aligned cell text. A column value wider than its width wraps when <see cref="ListView.ItemHeight"/> is greater
    ///     than one.
    /// </summary>
    private static string CellText (ListView listView, object? value, int column, int line, int width, int itemHeight)
    {
        Alignment horizontal = HeaderAt (listView, column)?.MemberHorizontalAlignment ?? listView.ItemsHorizontalAlignment;

        if (itemHeight > 1 && TryGetColumnText (listView, value, column, out string columnText))
        {
            Alignment vertical = HeaderAt (listView, column) is { } header
                                     ? header.MemberVerticalAlignment
                                     : listView.ItemsVerticalAlignment;

            return Align (AlignedWrappedLine (columnText, width, line, itemHeight, vertical), width, horizontal, columnText);
        }

        return Align (CellLine (listView, value, column, line), width, horizontal);
    }

    /// <summary>Wrapped rows of <paramref name="text"/> at <paramref name="width"/>, or hard breaks when the width is unknown.</summary>
    private static int LineCount (string? text, int width)
    {
        if (string.IsNullOrEmpty (text))
        {
            return 1;
        }

        if (width <= 0)
        {
            return Math.Max (1, TextFormatter.SplitNewLine (text).Count);
        }

        return Math.Max (1, WrapLines (text, width).Count);
    }

    /// <summary>Tallest wrapped column of one item. The item is at least one row.</summary>
    private int ColumnLineCount (ListView listView, object? value)
    {
        int columnCount = Math.Min (ColumnCount (listView), _columnWidths.Length);
        int margin = Math.Max (0, listView.ColumnMargin);
        int height = 1;

        for (int c = 0; c < columnCount; c++)
        {
            if (c < _columnStarts.Length && _columnStarts [c] < 0)
            {
                continue;
            }

            if (!TryGetColumnText (listView, value, c, out string columnText))
            {
                continue;
            }

            int gap = c < columnCount - 1 ? margin : 0;
            int contentWidth = Math.Max (0, _columnWidths [c] - gap);
            height = Math.Max (height, LineCount (columnText, contentWidth));
        }

        return height;
    }

    /// <summary>
    ///     Full text of one column. A property comes from <see cref="ListView.ColumnHeader.MemberName"/>. A string item
    ///     is the first column. A list or array item places element <paramref name="column"/> in that column. Line
    ///     breaks stay in the column that contains them.
    /// </summary>
    private static bool TryGetColumnText (ListView listView, object? value, int column, out string text)
    {
        text = string.Empty;

        if (value is null)
        {
            return false;
        }

        if (value is not (string or IList) && HeaderAt (listView, column) is { MemberName.Length: > 0 } header)
        {
            text = FormatMember (value, header);

            return true;
        }

        if (value is string source && column == 0)
        {
            text = source;

            return true;
        }

        if (value is not IList cells || column < 0 || column >= cells.Count)
        {
            return false;
        }

        object? cell = cells [column];

        if (cell is null)
        {
            text = " ";

            return true;
        }

        if (HeaderAt (listView, column) is { } cellHeader)
        {
            text = FormatText (cell.ToString () ?? string.Empty, cellHeader);

            return true;
        }

        text = cell.ToString () ?? " ";

        return true;
    }

    /// <summary>
    ///     Text for one column on one row of an item. Each column keeps its own value. Further lines of that value use
    ///     the extra rows when <see cref="ListView.ItemHeight"/> is greater than one.
    /// </summary>
    private static string CellLine (ListView listView, object? value, int column, int line)
    {
        if (value is null)
        {
            return " ";
        }

        if (TryGetColumnText (listView, value, column, out string columnText))
        {
            List<string> columnLines = TextFormatter.SplitNewLine (columnText);

            if (line < 0 || line >= columnLines.Count)
            {
                return " ";
            }

            return columnLines [line];
        }

        if (listView.ColumnHeaders is { Count: > 0 })
        {
            return " ";
        }

        string text = value as string ?? value.ToString () ?? string.Empty;
        List<string> split = TextFormatter.SplitNewLine (text);

        if (line < 0 || line >= split.Count)
        {
            return " ";
        }

        return split [line];
    }

    private static int ColumnCount (ListView listView)
    {
        List<ListView.ColumnHeader>? headers = listView.ColumnHeaders;

        if (headers is not { Count: > 0 })
        {
            return 1;
        }

        return headers.Count;
    }

    private static string FormatMember (object source, ListView.ColumnHeader header)
    {
        if (string.IsNullOrEmpty (header.MemberName))
        {
            return " ";
        }

        object? raw = GetMemberValue (source, header.MemberName);

        if (raw is null)
        {
            return " ";
        }

        if (string.IsNullOrEmpty (header.MemberFormat))
        {
            return raw.ToString () ?? " ";
        }

        object converted = Convert.ChangeType (raw, header.MemberType);

        return string.Format (header.MemberFormat, converted);
    }

    // A #pragma only silences the analyzer in this build. The attribute is stored in the assembly, so it also applies when an
    // app that uses Terminal.Gui is trimmed or published with Native AOT.
    [UnconditionalSuppressMessage (
        "Trimming",
        "IL2075",
        Justification = "The public properties of T are preserved by its DynamicallyAccessedMembers annotation. Apps must preserve properties declared only on types derived from T.")]
    private static object? GetMemberValue (object source, string memberName) => source.GetType ().GetProperty (memberName)?.GetValue (source);

    private static string FormatText (string text, ListView.ColumnHeader header)
    {
        object converted = Convert.ChangeType (text, header.MemberType);

        return string.Format (header.MemberFormat ?? "{0}", converted);
    }

    private static ListView.ColumnHeader? HeaderAt (ListView listView, int index)
    {
        List<ListView.ColumnHeader>? headers = listView.ColumnHeaders;

        if (headers is not { Count: > 0 } || index < 0 || index >= headers.Count)
        {
            return null;
        }

        return headers [index];
    }

    private static string HeaderTitle (ListView.ColumnHeader? header, int index)
    {
        if (header is not null && !string.IsNullOrEmpty (header.HeaderName))
        {
            return header.HeaderName;
        }

        if (header is not null && !string.IsNullOrEmpty (header.MemberName))
        {
            return header.MemberName;
        }

        return $"Col{index}";
    }

    /// <summary>
    ///     Aligned header text for one row inside <see cref="ListView.ColumnHeader.Height"/>. A line wider than
    ///     <paramref name="width"/> wraps when wrapping is enabled and the header is taller than one row.
    ///     Later rows of a taller band are blank.
    /// </summary>
    private string HeaderLine (ListView listView, ListView.ColumnHeader? columnHeader, int column, int row, int width)
    {
        int height = Math.Max (1, columnHeader?.Height ?? 1);
        Alignment vertical = columnHeader?.HeaderVerticalAlignment ?? listView.HeadersVerticalAlignment;
        bool sorted = _sortColumn == column;
        int textWidth = sorted ? Math.Max (0, width - 1) : width;
        Alignment horizontal = columnHeader?.HeaderHorizontalAlignment ?? listView.HeadersAlignment;
        string title = HeaderTitle (columnHeader, column);
        string line = HeaderTextLine (title, row, height, textWidth, vertical, columnHeader?.WrapText ?? true);

        if (!sorted || row != 0 || width <= 0)
        {
            return Align (line, width, horizontal, title);
        }

        return Align (line, textWidth, horizontal, title)
               + (_sortDescending ? Glyphs.DownArrow : Glyphs.UpArrow);
    }

    private void MeasureColumns (ListView listView, int width)
    {
        int height = Math.Max (1, listView.ItemHeight);
        int columnCount = ColumnCount (listView);
        int margin = Math.Max (0, listView.ColumnMargin);
        _columnStarts = new int [columnCount];
        _columnWidths = new int [columnCount];
        int used = 0;

        for (int c = 0; c < columnCount; c++)
        {
            ListView.ColumnHeader? header = HeaderAt (listView, c);

            if (header is { Width: -1 })
            {
                _columnStarts [c] = -1;
                _columnWidths [c] = 0;

                continue;
            }

            bool wrapInsideViewport = listView.ItemAutoHeight || listView.ItemHeight > 1;
            int contentWidth = header is null || header.Width == 0 ? MeasureCell (listView, c, height) : 0;
            int columnWidth;
            int remaining = Math.Max (0, width - used);

            if (header is null || header.Width == 0)
            {
                if (c == columnCount - 1)
                {
                    columnWidth = Math.Max (contentWidth, remaining);

                    // A tall item can show the rest of a long value on its extra rows. Keep the last auto
                    // column inside the viewport so that text wraps instead of widening the list.
                    if (wrapInsideViewport && remaining > 0 && columnWidth > remaining)
                    {
                        columnWidth = remaining;
                    }
                }
                else
                {
                    columnWidth = contentWidth;

                    if (wrapInsideViewport && columnWidth > 0)
                    {
                        int later = columnCount - c - 1;
                        int reserved = later * (1 + margin);
                        int available = Math.Max (1, remaining - reserved);

                        if (columnWidth > available)
                        {
                            columnWidth = available;
                        }
                    }
                }
            }
            else
            {
                columnWidth = Math.Max (header.Width, 0);
            }

            if (header is null || header.Width == 0)
            {
                columnWidth = Math.Max (columnWidth, listView.GetUnwrappedBandWidth (header, c, _sortColumn == c ? 1 : 0));
            }

            int gap = c < columnCount - 1 ? margin : 0;
            _columnStarts [c] = used;
            _columnWidths [c] = columnWidth + gap;
            used += _columnWidths [c];
        }

        MaxItemLength = Math.Max (used, 0);
    }

    private int MeasureCell (ListView listView, int column, int height)
    {
        int max = 0;
        ListView.ColumnHeader? header = HeaderAt (listView, column);

        if (header is not null)
        {
            max = TextFormatter.GetWidestLineLength (HeaderTitle (header, column));
        }

        if (listView.ShowColumnFooters && FooterAt (listView, column) is { } footer)
        {
            string formatted = ListView.FormatFooterText (footer, header);
            max = Math.Max (max, TextFormatter.GetWidestLineLength (formatted));
        }

        if (_source is null)
        {
            return max;
        }

        CultureInfo culture = CultureInfo.CurrentCulture;
        if (_measuredCellWidths.TryGetValue (
                                            column,
                                            out (int Height, bool AutoHeight, string? Member, Type? Type, string? Format, CultureInfo Culture, int Width) cached)
            && (cached.Height, cached.AutoHeight, cached.Member, cached.Type, cached.Format, cached.Culture)
               == (height, listView.ItemAutoHeight, header?.MemberName, header?.MemberType, header?.MemberFormat, culture))
        {
            return Math.Max (max, cached.Width);
        }

        int cellWidth = 0;

        for (int i = 0; i < _source.Count; i++)
        {
            if (listView.ItemAutoHeight && TryGetColumnText (listView, _source [i], column, out string columnText))
            {
                cellWidth = Math.Max (cellWidth, TextFormatter.GetWidestLineLength (columnText));

                continue;
            }

            for (int line = 0; line < height; line++)
            {
                cellWidth = Math.Max (cellWidth, CellLine (listView, _source [i], column, line).GetColumns ());
            }
        }

        _measuredCellWidths [column] = (height, listView.ItemAutoHeight, header?.MemberName, header?.MemberType, header?.MemberFormat, culture, cellWidth);

        return Math.Max (max, cellWidth);
    }

    void IListViewLayout.RenderColumnHeader (ListView container, int col, int line, int width, int viewportX)
    {
        if (_columnWidths.Length == 0 && container.ColumnHeaders is { Count: > 0 })
        {
            MeasureColumns (container, Math.Max (width, 0));
        }

        int band = container.HeaderRowCount;

        for (int r = Math.Max (0, -line); r < band; r++)
        {
            if (line + r >= container.Viewport.Height)
            {
                break;
            }

            string text = container.ColumnHeaders is not { Count: > 0 }
                              ? r == 0
                                    ? Align ("Col0", Math.Max (width, 0), container.HeadersAlignment)
                                    : string.Empty
                              : BuildRowText (container, null, r, true, width, 1);
            container.Move (Math.Max (col - viewportX, 0), line + r);
            ListView.DrawClippedListText (container, text, width, viewportX);
        }
    }

    /// <inheritdoc/>
    public void RenderColumnFooter (ListView listView, int col, int line, int width, int viewportX)
    {
        if (_columnWidths.Length == 0 && listView.ColumnHeaders is { Count: > 0 })
        {
            MeasureColumns (listView, Math.Max (width, 0));
        }

        int band = listView.FooterRowCount;

        for (int r = Math.Max (0, -line); r < band; r++)
        {
            if (line + r >= listView.Viewport.Height)
            {
                break;
            }

            listView.Move (Math.Max (col - viewportX, 0), line + r);
            ListView.DrawClippedListText (listView, FooterRowText (listView, r, width), width, viewportX);
        }
    }

    private string FooterRowText (ListView listView, int row, int width)
    {
        List<ListView.ColumnFooter>? footers = listView.ColumnFooters;

        if (footers is not { Count: > 0 })
        {
            if (row > 0)
            {
                return string.Empty;
            }

            return Align ("Footer0", Math.Max (width, 0), listView.FootersHorizontalAlignment);
        }

        if (listView.ColumnHeaders is not { Count: > 0 } || _columnWidths.Length == 0)
        {
            ListView.ColumnFooter footer = footers [0];
            ListView.ColumnHeader? header = HeaderAt (listView, 0);
            int footerHeight = Math.Max (1, footer.Height);
            width = Math.Max (width, listView.GetUnwrappedBandWidth (header, 0));

            if (row < 0 || row >= footerHeight)
            {
                return Align (string.Empty, width, footer.ResolveHorizontalAlignment (header, listView.FootersHorizontalAlignment));
            }

            string formatted = ListView.FormatFooterText (footer, header);
            string line = HeaderTextLine (
                                           formatted,
                                           row,
                                           footerHeight,
                                           width,
                                           footer.ResolveVerticalAlignment (header, listView.FootersVerticalAlignment),
                                           footer.WrapText);

            return Align (line, width, footer.ResolveHorizontalAlignment (header, listView.FootersHorizontalAlignment), formatted);
        }

        StringBuilder builder = new ();
        int columnCount = ColumnCount (listView);
        int margin = Math.Max (0, listView.ColumnMargin);

        for (int c = 0; c < columnCount && c < _columnWidths.Length; c++)
        {
            if (c < _columnStarts.Length && _columnStarts [c] < 0)
            {
                continue;
            }

            int columnWidth = _columnWidths [c];
            int gap = c < columnCount - 1 ? margin : 0;
            int contentWidth = Math.Max (0, columnWidth - gap);
            ListView.ColumnHeader? columnHeader = HeaderAt (listView, c);
            ListView.ColumnFooter? footer = c < footers.Count ? footers [c] : null;
            string line = string.Empty;
            string formatted = string.Empty;
            Alignment horizontal = listView.FootersHorizontalAlignment;

            if (footer is not null)
            {
                int footerHeight = Math.Max (1, footer.Height);
                horizontal = footer.ResolveHorizontalAlignment (columnHeader, listView.FootersHorizontalAlignment);

                if (row >= 0 && row < footerHeight)
                {
                    formatted = ListView.FormatFooterText (footer, columnHeader);
                    line = HeaderTextLine (
                                            formatted,
                                            row,
                                            footerHeight,
                                            contentWidth,
                                            footer.ResolveVerticalAlignment (columnHeader, listView.FootersVerticalAlignment),
                                            footer.WrapText);
                }
            }

            builder.Append (Align (line, contentWidth, horizontal, formatted));

            if (gap > 0)
            {
                builder.Append (new string (' ', gap));
            }
        }

        return builder.ToString ();
    }

    private static ListView.ColumnFooter? FooterAt (ListView listView, int index)
    {
        List<ListView.ColumnFooter>? footers = listView.ColumnFooters;

        if (footers is not { Count: > 0 } || index < 0 || index >= footers.Count)
        {
            return null;
        }

        return footers [index];
    }

    private void RenderMultiLine (ListView container, int item, int col, int line, int width, int viewportX)
    {
        if (_columnWidths.Length == 0
            && (container.ColumnHeaders is { Count: > 0 } || (!container.ItemAutoHeight && container.ItemHeight > 1)))
        {
            MeasureColumns (container, Math.Max (width, 0));
        }

        int sourceIndex = GetSourceIndex (item);
        object? value = _source is not null && sourceIndex >= 0 && sourceIndex < _source.Count ? _source [sourceIndex] : null;
        int height = container.ItemAutoHeight
                         ? Math.Max (1, MeasureItemHeight (container, item))
                         : Math.Max (1, container.ItemHeight);

        for (int r = 0; r < height; r++)
        {
            if (line + r >= container.Viewport.Height)
            {
                break;
            }

            container.Move (Math.Max (col - viewportX, 0), line + r);
            ListView.DrawClippedListText (container, BuildRowText (container, value, r, false, width, height), width, viewportX);
        }
    }

    private void Source_CollectionChanged (object? sender, NotifyCollectionChangedEventArgs e)
    {
        RememberDisplayOrder ();

        for (int i = 0; i < _previousToCurrentSourceIndex.Length; i++)
        {
            _previousToCurrentSourceIndex [i] = RemapSourceIndex (_previousToCurrentSourceIndex [i], e);
        }

        _measuredCellWidths.Clear ();
        RemapMarks (e);
        RebuildDisplayOrder (_listView);

        if (SuspendCollectionChangedEvent)
        {
            _hasSuspendedChanges = true;

            return;
        }

        CollectionChanged?.Invoke (sender, e);
    }

    private void RememberDisplayOrder ()
    {
        if (!_hasSuspendedChanges)
        {
            _previousDisplayOrder = _displayOrder;
            _previousSourceItems = _sourceItems;
            _previousToCurrentSourceIndex = [.. Enumerable.Range (0, _count)];
        }
    }

    private int GetRemappedSourceIndex (int displayIndex) =>
        displayIndex >= 0 && displayIndex < _previousDisplayOrder.Length
            ? _previousToCurrentSourceIndex [_previousDisplayOrder [displayIndex]]
            : -1;

    private int GetSourceIndexBeforeCollectionChanges (int displayIndex) =>
        _hasSuspendedChanges ? GetRemappedSourceIndex (displayIndex) : GetSourceIndex (displayIndex);

    void IListViewSortable.CompleteReorder ()
    {
        if (!_hasSuspendedChanges)
        {
            return;
        }

        // A sort during a batch has already remapped selection through the changes so far.
        _previousDisplayOrder = _displayOrder;
        _previousSourceItems = _sourceItems;
        _previousToCurrentSourceIndex = [.. Enumerable.Range (0, _count)];
    }

    private int GetSourceIndex (int displayIndex) =>
        displayIndex >= 0 && displayIndex < _displayOrder.Length ? _displayOrder [displayIndex] : -1;

    private int HeaderColumnAt (ListView listView, int x)
    {
        if (listView.ColumnHeaders is not { Count: > 0 })
        {
            return -1;
        }

        if (_columnWidths.Length == 0)
        {
            MeasureColumns (listView, Math.Max (0, listView.Viewport.Width - (listView.ShowMarks ? 2 : 0)));
        }

        int contentX = x + listView.Viewport.X - (listView.ShowMarks ? 2 : 0);

        for (int i = 0; i < _columnStarts.Length; i++)
        {
            if (_columnStarts [i] < 0 || contentX < _columnStarts [i] || contentX >= _columnStarts [i] + _columnWidths [i])
            {
                continue;
            }

            return i;
        }

        return -1;
    }

    private void RebuildDisplayOrder (ListView? listView = null)
    {
        if (_source is null)
        {
            _displayOrder = [];
            _sourceItems = [];

            return;
        }

        List<T> sourceItems = [];

        for (int i = 0; i < _source.Count; i++)
        {
            sourceItems.Add (_source [i]);
        }

        _sourceItems = sourceItems;
        _displayOrder = [.. Enumerable.Range (0, _source.Count)];

        if (_sortColumn < 0 || listView is null)
        {
            return;
        }

        Array.Sort (_displayOrder, (left, right) => CompareSourceItems (listView, left, right));
    }

    private int CompareSourceItems (ListView listView, int left, int right)
    {
        object? leftValue = GetColumnValue (listView, _source! [left], _sortColumn);
        object? rightValue = GetColumnValue (listView, _source [right], _sortColumn);
        int result = CompareValues (leftValue, rightValue);

        if (_sortDescending)
        {
            result = -result;
        }

        return result != 0 ? result : left.CompareTo (right);
    }

    private static int CompareValues (object? left, object? right)
    {
        if (ReferenceEquals (left, right))
        {
            return 0;
        }

        if (left is null)
        {
            return -1;
        }

        if (right is null)
        {
            return 1;
        }

        if (left is IComparable comparable && left.GetType () == right.GetType ())
        {
            return comparable.CompareTo (right);
        }

        return CultureInfo.CurrentCulture.CompareInfo.Compare (left.ToString (), right.ToString (), CompareOptions.None);
    }

    private static object? GetColumnValue (ListView listView, object? value, int column)
    {
        if (value is null)
        {
            return null;
        }

        ListView.ColumnHeader? header = HeaderAt (listView, column);
        object? raw = value;

        if (value is not (string or IList) && header is { MemberName.Length: > 0 })
        {
            raw = GetMemberValue (value, header.MemberName);
        }
        else if (value is string && column != 0)
        {
            return null;
        }
        else if (value is IList cells)
        {
            raw = column >= 0 && column < cells.Count ? cells [column] : null;
        }

        if (raw is null || header is null)
        {
            return raw;
        }

        try
        {
            return Convert.ChangeType (raw, header.MemberType, CultureInfo.CurrentCulture);
        }
        catch (InvalidCastException)
        {
            return raw;
        }
        catch (FormatException)
        {
            return raw;
        }
        catch (OverflowException)
        {
            return raw;
        }
    }
}
