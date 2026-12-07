namespace Terminal.Gui.Views;

public partial class TextField
{
    /// <summary>
    ///     Sets the insertion point based on a mouse event by converting the mouse's screen X coordinate
    ///     to a logical text position.
    /// </summary>
    /// <param name="mouse">The mouse event containing the screen position.</param>
    /// <returns>The resulting <see cref="InsertionPoint"/> after positioning.</returns>
    private int SetInsertionPointFromMouse (Mouse mouse)
    {
        if (UsesDirectionalLayout)
        {
            int position = GetMouseTextAxisPosition (mouse);
            if (_isButtonPressed && ScrollDirectionalSelection (position))
            {
                return InsertionPoint;
            }

            (int index, bool trailing) = GetDirectionalInsertionIndex (position, _isButtonPressed);
            InsertionPoint = index;

            if (trailing && InsertionPoint == index)
            {
                _caretAfterPreviousGrapheme = true;
                UpdateCursor ();
            }

            return InsertionPoint;
        }

        // Clamp mouse inside viewport -> Viewport.Width - 1 is used because it's a 0 based index
        int pX = Math.Clamp (mouse.Position!.Value.X, 0, Math.Max (Viewport.Width - 1, 0));

        int colsWidth = TextModel.CursorColumn (_text, _text.Count, 0, out List<int> glyphWidths, out _);
        _ = TextModel.GetColumnWidthsBeforeStart (glyphWidths, ScrollOffset, out _, out int startIndex);

        int middleWidth = Viewport.Width / 2;
        int desiredInsertion = GetInsertionIndex ();
        int movement = desiredInsertion - _lastMouseInsertionPoint;

        // Convert relative position to absolute and clamp to valid range
        if (ScrollOffset + pX > colsWidth || (SelectedLength > 0 && pX >= Math.Max (Viewport.Width - 1, 0)))
        {
            ScrollOffset = Math.Max (colsWidth - Viewport.Width + 1, 0);
            InsertionPoint = _text.Count;
        }
        else if (ScrollOffset + pX == 0
                 || (pX == 0 && (SelectedLength > 0
                                 || (mouse.Flags == (MouseFlags.LeftButtonPressed | MouseFlags.PositionReport)
                                     && _selectionAnchor >= 0 && InsertionPoint > startIndex))))
        {
            InsertionPoint = ScrollOffset = 0;
        }
        else if (SelectedLength > 0 && pX > middleWidth && movement > 0)
        {
            // Scroll right
            int delta = pX - middleWidth;
            ScrollOffset = Math.Max (Math.Min (ScrollOffset + delta, Math.Max (0, colsWidth - Viewport.Width)), ScrollOffset);
            _lastMouseInsertionPoint = InsertionPoint = GetInsertionIndex ();
        }
        else if (SelectedLength > 0 && pX < middleWidth && movement < 0)
        {
            // Scroll left
            int delta = middleWidth - pX;
            ScrollOffset = Math.Min (Math.Max (0, ScrollOffset - delta), ScrollOffset);
            _lastMouseInsertionPoint = InsertionPoint = GetInsertionIndex ();
        }
        else if (SelectedLength > 0)
        {
            _lastMouseInsertionPoint = InsertionPoint = GetInsertionIndex ();
        }
        else if (mouse.Flags == MouseFlags.LeftButtonClicked && (pX == 0 || (pX == 1 && glyphWidths [startIndex] > 1)) && ScrollOffset > 0)
        {
            InsertionPoint = startIndex;
            ScrollOffset = TextModel.CalculateLeftColumn (_text, ScrollOffset, InsertionPoint, Viewport.Width);
            SetNeedsDraw ();
            UpdateCursor ();
        }
        else if (mouse.Flags == MouseFlags.LeftButtonClicked
                 && (pX == Math.Max (Viewport.Width - 1, 0) || (pX == Math.Max (Viewport.Width - 2, 0) && startIndex + Math.Max (Viewport.Width - 2, 0) < glyphWidths.Count && glyphWidths [startIndex + Math.Max (Viewport.Width - 2, 0)] > 1))
                 && startIndex + pX <= _text.Count)
        {
            InsertionPoint = Math.Min (startIndex + pX, _text.Count);
            ScrollOffset = TextModel.CalculateLeftColumn (_text, ScrollOffset, InsertionPoint + 1, Viewport.Width);
            SetNeedsDraw ();
            UpdateCursor ();
        }
        else
        {
            InsertionPoint = GetInsertionIndex ();
        }

        return InsertionPoint;

        int GetInsertionIndex ()
        {
            int column = ScrollOffset + pX;
            int start = TextModel.GetColumnWidthsBeforeStart (glyphWidths, column, out _, out int index);

            if (mouse.Flags == (MouseFlags.LeftButtonPressed | MouseFlags.PositionReport)
                && index < glyphWidths.Count
                && glyphWidths [index] > 1
                && column - start >= (glyphWidths [index] + 1) / 2)
            {
                return index + 1;
            }

            return index;
        }
    }

    private int GetMouseTextAxisPosition (Mouse mouse) => IsVerticalText ? mouse.Position!.Value.Y : mouse.Position!.Value.X;

    private bool ScrollDirectionalSelection (int position)
    {
        int length = TextAxisLength;

        if (length <= 0 || (position > 0 && position < length - 1))
        {
            return false;
        }

        List<int> widths = GetTextAxisWidths ();
        _ = TextModel.GetColumnWidthsBeforeStart (widths, ScrollOffset, out _, out int start);
        bool towardEnd = (position >= length - 1) != HasReverseTextDirection;
        int end = start + GetDirectionalLayout (widths, start, out _).Length;

        if (towardEnd ? end >= _text.Count : start == 0)
        {
            return false;
        }

        InsertionPoint = towardEnd ? end : start - 1;
        Adjust ();

        return true;
    }

    private (int Index, bool Trailing) GetDirectionalInsertionIndex (int position, bool dragging)
    {
        List<int> widths = GetTextAxisWidths ();
        _ = TextModel.GetColumnWidthsBeforeStart (widths, ScrollOffset, out _, out int start);
        (int Index, bool RightToLeft) [] visualOrder = GetDirectionalLayout (widths, start, out int column);
        (int Index, bool Trailing) insertion = (start, false);
        bool hit = false;

        foreach ((int index, bool rightToLeft) in visualOrder)
        {
            int width = widths [index];
            int nextColumn = column + width;

            // At a run boundary two logical positions can share a visual edge.
            if (dragging && index == _selectionAnchor
                         && (rightToLeft ? position == column - 1 : position == nextColumn))
            {
                return (index + 1, true);
            }

            if (!hit && position < nextColumn)
            {
                bool trailing = position < column
                                    ? rightToLeft
                                    : width > 1 && ((position - column >= (width + 1) / 2) != rightToLeft);
                insertion = (index + (trailing ? 1 : 0), trailing);
                hit = true;
            }

            if (!hit)
            {
                insertion = (index + (rightToLeft ? 0 : 1), !rightToLeft);
            }

            column = nextColumn;
        }

        return insertion;
    }

    private bool _isButtonPressed;
    private bool _isButtonReleased;
    private bool _focusSetByMouse;
    private bool _selectingByMouse;
    private int _lastMouseInsertionPoint;
    private int _mousePressColumn;

    /// <inheritdoc/>
    protected override bool OnMouseEvent (Mouse ev)
    {
        try
        {
            return HandleMouseEvent (ev);
        }
        finally
        {
            _selectingByMouse = false;
        }
    }

    private bool HandleMouseEvent (Mouse ev)
    {
        if (ev is { IsPressed: false, IsReleased: false }
            && !ev.Flags.HasFlag (MouseFlags.PositionReport)
            && !ev.Flags.HasFlag (MouseFlags.LeftButtonClicked)
            && !ev.Flags.HasFlag (MouseFlags.LeftButtonDoubleClicked)
            && !ev.Flags.HasFlag (MouseFlags.LeftButtonTripleClicked)
            && ContextMenu is { }
            && !ev.Flags.HasFlag (ContextMenu.MouseFlags))
        {
            return false;
        }

        if (!CanFocus)
        {
            return false;
        }

        if (!HasFocus && ev.Flags != MouseFlags.PositionReport)
        {
            _focusSetByMouse = true;
            SetFocus ();
        }

        // Give autocomplete first opportunity to respond to mouse clicks
        if (SelectedLength == 0 && Autocomplete is { } && Autocomplete.OnMouseEvent (ev, true))
        {
            return true;
        }

        if (ev.Flags == MouseFlags.LeftButtonClicked)
        {
            if (_isButtonReleased)
            {
                _isButtonReleased = false;

                if (_selectionAnchor > -1)
                {
                    return true;
                }
            }

            _selectingByMouse = true;
            SetInsertionPointFromMouse (ev);
        }
        else if (ev.Flags == MouseFlags.LeftButtonPressed)
        {
            if (_selectionAnchor > -1)
            {
                ClearAllSelection ();
            }

            EnsureHasFocus ();
            _selectingByMouse = true;
            SetInsertionPointFromMouse (ev);

            _mousePressColumn = ScrollOffset + Math.Clamp (GetMouseTextAxisPosition (ev), 0, Math.Max (TextAxisLength - 1, 0));
            _isButtonPressed = true;
        }
        else if (ev.Flags == (MouseFlags.LeftButtonPressed | MouseFlags.PositionReport) && _isButtonPressed)
        {
            if (_selectionAnchor == -1 && ScrollOffset + GetMouseTextAxisPosition (ev) == _mousePressColumn)
            {
                return true;
            }

            _selectingByMouse = true;
            if (_selectionAnchor == -1)
            {
                _ = TextModel.CursorColumn (_text, _text.Count, 0, out List<int> widths, out _);
                int anchor;

                if (UsesDirectionalLayout)
                {
                    anchor = GetDirectionalInsertionIndex (_mousePressColumn - ScrollOffset, dragging: false).Index;
                }
                else
                {
                    int start = TextModel.GetColumnWidthsBeforeStart (widths, _mousePressColumn, out _, out anchor);

                    if (anchor < widths.Count && widths [anchor] > 1
                        && _mousePressColumn - start >= (widths [anchor] + 1) / 2)
                    {
                        anchor++;
                    }
                }

                _insertionPoint = anchor;
                PrepareSelection (anchor);
            }
            int x = SetInsertionPointFromMouse (ev);
            PrepareSelection (x);

            if (App is null || !App.Mouse.IsGrabbed (this))
            {
                App?.Mouse.GrabMouse (this);
            }
        }
        else if (ev.Flags == MouseFlags.LeftButtonReleased)
        {
            _selectingByMouse = false;
            _isButtonReleased = true;
            _isButtonPressed = false;
            App?.Mouse.UngrabMouse ();
        }
        else if (ev.Flags == MouseFlags.LeftButtonDoubleClicked)
        {
            EnsureHasFocus ();
            int x = SetInsertionPointFromMouse (ev);
            (int startCol, int col, int row)? newPos = GetModel ().ProcessDoubleClickSelection (x, x, 0, UseSameRuneTypeForWords, SelectWordOnlyOnDoubleClick);

            if (newPos is null)
            {
                return true;
            }

            SelectedStart = newPos.Value.startCol;
            InsertionPoint = newPos.Value.col;
        }
        else if (ev.Flags == MouseFlags.LeftButtonTripleClicked)
        {
            EnsureHasFocus ();
            SetInsertionPointFromMouse (ev);
            ClearAllSelection ();
            PrepareSelection (0, _text.Count);
        }
        else if (ev.Flags == ContextMenu?.MouseFlags)
        {
            ShowContextMenu (false);
        }

        return true;

        void EnsureHasFocus ()
        {
            if (HasFocus)
            {
                return;
            }
            _focusSetByMouse = true;
            SetFocus ();
        }
    }
}
