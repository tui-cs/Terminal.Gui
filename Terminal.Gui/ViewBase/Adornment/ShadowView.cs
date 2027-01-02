namespace Terminal.Gui.ViewBase;

/// <summary>
///     Draws a shadow on the right or bottom of the view. Used internally by <see cref="Margin"/>.
/// </summary>
internal class ShadowView : View
{
    /// <inheritdoc/>
    protected override bool OnDrawingText () => true;

    /// <inheritdoc/>
    protected override bool OnClearingViewport () =>

        // Prevent clearing (so we can have transparency)
        true;

    /// <inheritdoc/>
    protected override bool OnDrawingContent (DrawContext? context)
    {
        OutputBufferImpl? buffer = Driver?.GetOutputBuffer () as OutputBufferImpl;
        buffer?.CurrentShadow = _shadowId;

        try
        {
            DrawShadow ();
        }
        finally
        {
            buffer?.CurrentShadow = null;
        }

        // Report the drawn region so that Margin's CachedDrawnRegion includes shadow cells.
        context?.AddDrawnRectangle (ViewportToScreen (Viewport));

        return true;
    }

    private void DrawShadow ()
    {
        switch (ShadowStyle)
        {
            case ShadowStyles.Opaque:
                if (Orientation == Orientation.Vertical)
                {
                    DrawVerticalShadowOpaque (Viewport);
                }
                else
                {
                    DrawHorizontalShadowOpaque (Viewport);
                }

                break;

            case ShadowStyles.Transparent:
                if (Orientation == Orientation.Vertical)
                {
                    DrawVerticalShadowTransparent (Viewport);
                }
                else
                {
                    DrawHorizontalShadowTransparent ();
                }

                break;
        }
    }

    /// <summary>
    ///     Gets or sets the orientation of the shadow.
    /// </summary>
    public Orientation Orientation { get; set; }

    public override ShadowStyles? ShadowStyle
    {
        get;
        set
        {
            Visible = value is not null;
            field = value;

            ViewportSettings |= ViewportSettingsFlags.TransparentMouse;
        }
    }

    // Identifies this shadow in the output buffer. It is not the view itself, so that the buffer does not keep the view alive.
    private readonly object _shadowId = new ();

    // A partial redraw may draw the shadow again without first redrawing the cells under it. Applying it again to a cell
    // that still shows it would make that cell darker on every redraw.
    private bool IsAlreadyDrawn (Point location) =>
        Driver?.GetOutputBuffer () is OutputBufferImpl buffer && buffer.IsShadowedBy (location.X, location.Y, _shadowId);

    private void DrawOpaqueGlyph (int col, int row, Rune glyph)
    {
        Point location = ViewportToScreen (new Point (col, row));

        if (IsAlreadyDrawn (location))
        {
            return;
        }

        SetAttribute (GetAttributeUnderLocation (location));
        AddRune (col, row, glyph);
    }

    private void DrawHorizontalShadowOpaque (Rectangle rectangle)
    {
        // Draw the start glyph
        DrawOpaqueGlyph (0, 0, Glyphs.ShadowHorizontalStart);

        // Fill the rest of the rectangle with the glyph - note we skip the last since vertical will draw it
        for (var i = 1; i < rectangle.Width - 1; i++)
        {
            DrawOpaqueGlyph (i, 0, Glyphs.ShadowHorizontal);
        }

        // Last is special
        DrawOpaqueGlyph (rectangle.Width - 1, 0, Glyphs.ShadowHorizontalEnd);
    }

    private void DrawHorizontalShadowTransparent ()
    {
        Rectangle screen = ViewportToScreen (Viewport);

        for (int r = Math.Max (0, screen.Y); r < screen.Y + screen.Height; r++)
        {
            for (int c = Math.Max (0, screen.X + 1); c < screen.X + screen.Width; c++)
            {
                if (!(c < ScreenContents?.GetLength (1)) || !(r < ScreenContents?.GetLength (0)))
                {
                    continue;
                }

                string grapheme = ScreenContents [r, c].Grapheme;

                if (!IsAlreadyDrawn (new Point (c, r)))
                {
                    Driver?.Move (c, r);
                    SetAttribute (GetAttributeUnderLocation (new Point (c, r)));
                    AddStr (grapheme);
                }

                if (grapheme.GetColumns () > 1)
                {
                    c++;
                }
            }
        }
    }

    private void DrawVerticalShadowOpaque (Rectangle viewport)
    {
        // Draw the start glyph
        DrawOpaqueGlyph (0, 0, Glyphs.ShadowVerticalStart);

        // Fill the rest of the rectangle with the glyph
        for (var i = 1; i < viewport.Height - 1; i++)
        {
            DrawOpaqueGlyph (0, i, Glyphs.ShadowVertical);
        }
    }

    private void DrawVerticalShadowTransparent (Rectangle viewport)
    {
        Rectangle screen = ViewportToScreen (Viewport);

        // Fill in the rest of the rectangle
        for (int r = Math.Max (0, screen.Y); r < screen.Y + viewport.Height; r++)
        {
            for (int c = Math.Max (0, screen.X); c < screen.X + screen.Width; c++)
            {
                if (ScreenContents is null
                    || screen.X >= ScreenContents.GetLength (1)
                    || r >= ScreenContents.GetLength (0)
                    || c >= ScreenContents.GetLength (1)
                    || r >= ScreenContents.GetLength (0))
                {
                    continue;
                }

                string grapheme = ScreenContents [r, c].Grapheme;

                if (!IsAlreadyDrawn (new Point (c, r)))
                {
                    Driver?.Move (c, r);
                    SetAttribute (GetAttributeUnderLocation (new Point (c, r)));
                    AddStr (grapheme);
                }

                if (grapheme.GetColumns () > 1)
                {
                    c++;
                }
            }
        }
    }

    // BUGBUG: This will never really work completely right by looking at an underlying cell and trying
    // BUGBUG: to do transparency by adjusting colors. Instead, it might be possible to use the A in argb for this.
    // BUGBUG: See https://github.com/tui-cs/Terminal.Gui/issues/4491
    private Attribute GetAttributeUnderLocation (Point location)
    {
        if (SuperView is not AdornmentView
            || location.X < 0
            || location.X >= App?.Screen.Width
            || location.Y < 0
            || location.Y >= App?.Screen.Height
            || ScreenContents == null
            || location.Y < 0
            || location.Y >= ScreenContents.GetLength (0)
            || location.X < 0
            || location.X >= ScreenContents.GetLength (1))
        {
            return Attribute.Default;
        }

        Attribute? attribute = ScreenContents [location.Y, location.X].Attribute;

        if (attribute is null)
        {
            return Attribute.Default;
        }

        Attribute attr = attribute.Value;

        if (ShadowStyle == ShadowStyles.Opaque)
        {
            return new Attribute (Color.Black, attr.Background, attr.Style);
        }

        // Dim independently, then rescue the foreground so covered text stays
        // readable at WCAG 4.5:1. GetDimmerColor stays monotonic. Glyphs are
        // still copied from ScreenContents. Only the attribute is adjusted.
        Color dimmedBackground = attr.Background.GetDimmerColor (0.9);
        Color dimmedForeground = attr.Foreground.GetDimmerColor ().EnsureContrastAgainst (dimmedBackground);

        return new Attribute (dimmedForeground, dimmedBackground, attr.Style);
    }
}
