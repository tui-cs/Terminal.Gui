namespace Terminal.Gui.Views;

public partial class TextField
{
    /// <inheritdoc/>
    protected override bool OnDrawingText (DrawContext? context) => true;

    /// <inheritdoc/>
    protected override bool OnGettingAttributeForRole (in VisualRole role, ref Attribute currentAttribute)
    {
        if (role == VisualRole.Normal)
        {
            currentAttribute = GetAttributeForRole (VisualRole.Focus);

            return true;
        }

        return base.OnGettingAttributeForRole (role, ref currentAttribute);
    }

    private bool _isDrawing;
    private (TextDirection Direction, bool Automatic) _lastDrawDirection;

    private bool IsVerticalText => TextFormatter.IsVerticalDirection (TextDirection);
    private bool HasReverseTextDirection => RightToLeftText.IsReverseDirection (TextDirection);
    private bool UsesDirectionalLayout => IsVerticalText || HasReverseTextDirection
                                          || (UsesAutomaticTextDirection && RightToLeftText.ContainsRightToLeftText (Text));
    private bool UsesMixedLtrCaret => UsesAutomaticTextDirection && !HasReverseTextDirection
                                      && RightToLeftText.ContainsRightToLeftText (Text);
    private int TextAxisLength => IsVerticalText ? Viewport.Height : Viewport.Width;

    private Point GetTextAxisPoint (int position) => IsVerticalText ? new Point (0, position) : new Point (position, 0);

    private List<int> GetTextAxisWidths ()
    {
        if (IsVerticalText)
        {
            return [.. Enumerable.Repeat (1, _text.Count)];
        }

        _ = TextModel.CursorColumn (_text, _text.Count, 0, out List<int> widths, out _);

        return widths;
    }

    private (int Index, bool RightToLeft) [] GetDirectionalLayout (List<int> glyphWidths, int start, out int offset)
    {
        int end = start;
        int remaining = TextAxisLength;

        while (end < _text.Count && glyphWidths [end] <= remaining)
        {
            remaining -= glyphWidths [end++];
        }

        bool reverse = HasReverseTextDirection;
        offset = reverse ? remaining : 0;

        if (reverse || UsesAutomaticTextDirection)
        {
            return RightToLeftText.GetVisualOrder (_text, start, end - start, reverse);
        }

        return [.. Enumerable.Range (start, end - start).Select (index => (index, false))];
    }

    /// <inheritdoc/>
    protected override bool OnDrawingContent (DrawContext? context)
    {
        _isDrawing = true;

        // Cache attributes as GetAttributeForRole might raise events
        var selectedAttribute = new Attribute (GetAttributeForRole (VisualRole.Active));
        Attribute readonlyAttribute = GetAttributeForRole (VisualRole.ReadOnly);
        Attribute normalAttribute = GetAttributeForRole (VisualRole.Editable);

        SetSelectedStartSelectedLength ();

        SetAttribute (GetAttributeForRole (VisualRole.Normal));
        Move (0, 0);

        bool directional = UsesDirectionalLayout;

        (TextDirection Direction, bool Automatic) direction = (TextDirection, UsesAutomaticTextDirection);

        if (_lastDrawDirection != direction)
        {
            _lastDrawDirection = direction;
            UpdateCursor ();
        }

        List<int> glyphWidths;

        if (directional)
        {
            glyphWidths = GetTextAxisWidths ();
        }
        else
        {
            _ = TextModel.CursorColumn (_text, ScrollOffset, 0, out glyphWidths, out _);
        }

        _ = TextModel.GetColumnWidthsBeforeStart (glyphWidths, ScrollOffset, out int col, out int viewportX);

        int width = TextAxisLength;
        int tCount = _text.Count;

        (int Index, bool RightToLeft) []? visualOrder = null;
        int visibleCount = tCount - viewportX;

        if (directional)
        {
            visualOrder = GetDirectionalLayout (glyphWidths, viewportX, out col);
            visibleCount = visualOrder.Length;

            for (int padding = 0; padding < col; padding++)
            {
                Point point = GetTextAxisPoint (padding);
                AddRune (point.X, point.Y, (Rune)' ');
            }
        }

        for (int offset = 0; offset < visibleCount; offset++)
        {
            int idx = visualOrder is null ? viewportX + offset : visualOrder [offset].Index;
            string text = _text [idx];
            int cols = directional ? glyphWidths [idx] : text.GetColumns ();

            if (!Enabled)
            {
                // Disabled
                SetAttributeForRole (VisualRole.Disabled);
            }
            else if (idx == _insertionPoint && HasFocus && !Used && SelectedLength == 0 && !ReadOnly)
            {
                // Selected text
                SetAttribute (selectedAttribute);
            }
            else if (ReadOnly)
            {
                SetAttribute (idx >= _selectionStart && SelectedLength > 0 && idx < _selectionStart + SelectedLength ? selectedAttribute : readonlyAttribute);
            }
            else if (!HasFocus && Enabled)
            {
                // Normal text
                SetAttribute (normalAttribute);
            }
            else
            {
                SetAttribute (idx >= _selectionStart && SelectedLength > 0 && idx < _selectionStart + SelectedLength ? selectedAttribute : normalAttribute);
            }

            if (col + cols <= width && (!IsVerticalText || text.GetColumns () <= Viewport.Width))
            {
                if (directional)
                {
                    Point point = GetTextAxisPoint (col);
                    Move (point.X, point.Y);
                }

                AddStr (Secret ? Glyphs.Dot.ToString () : text);
            }

            if (!TextModel.SetCol (ref col, width, cols))
            {
                break;
            }

            if (visualOrder is null && idx + 1 < tCount && col + _text [idx + 1].GetColumns () > width)
            {
                break;
            }
        }

        SetAttribute (normalAttribute);

        // Fill rest of line with spaces
        for (int i = col; i < width; i++)
        {
            Point point = GetTextAxisPoint (i);
            AddRune (point.X, point.Y, (Rune)' ');
        }

        RenderCaption ();
        DrawAutocomplete ();

        _isDrawing = false;

        return true;
    }

    private void DrawAutocomplete ()
    {
        if (SelectedLength > 0)
        {
            return;
        }

        if (Autocomplete?.Context is null)
        {
            return;
        }

        var renderAt = new Point (Autocomplete.Context.CursorPosition, 0);

        Autocomplete.RenderOverlay (renderAt);
    }

    private void RenderCaption ()
    {
        if (HasFocus || string.IsNullOrEmpty (Title) || Text.Length > 0)
        {
            return;
        }

        // Ensure TitleTextFormatter has the current Title text
        // (should already be set by the Title property setter, but being defensive)
        if (TitleTextFormatter.Text != Title)
        {
            TitleTextFormatter.Text = Title;
        }

        Attribute captionAttribute = new (GetAttributeForRole (VisualRole.Editable).Foreground.GetDimmerColor (),
                                           GetAttributeForRole (VisualRole.Editable).Background);

        Attribute hotKeyAttribute = new (GetAttributeForRole (VisualRole.Editable).Foreground.GetDimmerColor (),
                                                   GetAttributeForRole (VisualRole.Editable).Background,
                                                   GetAttributeForRole (VisualRole.Editable).Style | TextStyle.Underline);

        // Use TitleTextFormatter to render the caption with hotkey support
        TitleTextFormatter.Draw (Driver, ViewportToScreen (new Rectangle (0, 0, Viewport.Width, 1)), captionAttribute, hotKeyAttribute);
    }
}
