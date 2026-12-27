namespace Terminal.Gui.Drivers;

/// <summary>Combines overlapping raster and overlay pixels before a terminal can replace one Sixel with another.</summary>
internal static class SixelCompositor
{
    internal static IReadOnlyList<RasterImageCommand> Compose (IReadOnlyList<RasterImageCommand> images, Cell [,]? contents = null)
    {
        RasterImageCommand []? frame = null;

        for (var i = 0; i < images.Count; i++)
        {
            RasterImageCommand overlay = images [i];

            if (!overlay.RenderAfterText || overlay.Pixels is null)
            {
                continue;
            }

            for (var j = 0; j < images.Count; j++)
            {
                RasterImageCommand image = images [j];
                Rectangle overlap = Rectangle.Intersect (image.DestinationCells, overlay.DestinationCells);

                if (image.RenderAfterText || image.Pixels is null || overlap.Width <= 0 || overlap.Height <= 0)
                {
                    continue;
                }

                Region visible = new (overlap);
                if (image.Clip is { } imageClip)
                {
                    visible.Intersect (imageClip);
                }

                if (overlay.Clip is { } overlayClip)
                {
                    visible.Intersect (overlayClip);
                }

                if (visible.IsEmpty ())
                {
                    continue;
                }

                // Both commands target the same terminal grid. A partial edge cell
                // occupies the same pitch as a full cell.
                Size cell = image.SixelCellPixelSize ?? overlay.SixelCellPixelSize
                            ?? new Size ((image.Pixels.GetLength (0) + image.DestinationCells.Width - 1) / image.DestinationCells.Width,
                                         (image.Pixels.GetLength (1) + image.DestinationCells.Height - 1) / image.DestinationCells.Height);
                frame ??= [.. images];

                if (ReferenceEquals (frame [j], image))
                {
                    frame [j] = CreateCanvas (image, cell, contents);
                    PrepareCombinedPalette (frame [j], image.PreparedSixelEncoder, overlay.Encoder);
                }
                else
                {
                    // Additional layers can introduce colors outside the two palettes.
                    frame [j].PreparedSixelEncoder = null;
                }

                if (ReferenceEquals (frame [i], overlay))
                {
                    frame [i] = overlay.CopyForFrame ();
                    frame [i].Clip = overlay.Clip?.Clone () ?? new Region (overlay.DestinationCells);
                }

                foreach (Rectangle part in visible.GetRectangles ())
                {
                    Blend (frame [j], overlay, part, cell);
                }

                // Only the remainder is still needed in the after-text pass.
                frame [i].Clip!.Exclude (visible);
            }
        }

        return frame ?? images;
    }

    // A fixed animation palette is known before drawing. Rebuilding the base image's
    // palette (e.g. Median Cut) on the UI thread for every frame can stall animation.
    private static void PrepareCombinedPalette (RasterImageCommand canvas, SixelEncoder? prepared, SixelEncoder? overlay)
    {
        if (prepared is null || prepared.Quantizer.Palette.Count == 0
            || overlay?.Quantizer.PaletteBuildingAlgorithm is not IStaticPaletteBuilder builder)
        {
            return;
        }

        int limit = Math.Min (prepared.Quantizer.MaxColors, overlay.Quantizer.MaxColors);
        List<Color> colors = builder.BuildPalette (limit).Where (color => color.A != 0).Distinct ().ToList ();

        if (colors.Count == 0 || colors.Count >= limit || colors.Any (color => color.A != 255))
        {
            return;
        }

        // Keep the animation colors stable and sample across the entire base palette
        // when the combined colors exceed the terminal's register count.
        Color [] background = [.. prepared.Quantizer.Palette.Except (colors)];
        int remaining = Math.Min (background.Length, limit - colors.Count);

        for (var i = 0; i < remaining; i++)
        {
            colors.Add (background [i * background.Length / remaining]);
        }

        canvas.PreparedSixelEncoder = canvas.Encoder!;
        canvas.PreparedSixelEncoder.Quantizer.SetPalette (colors);
    }

    private static RasterImageCommand CreateCanvas (RasterImageCommand image, Size cell, Cell [,]? contents)
    {
        RasterImageCommand result = image.CopyForFrame ();
        Color [,] source = image.Pixels!;
        int width = Math.Max (source.GetLength (0), image.DestinationCells.Width * cell.Width);
        int height = Math.Max (source.GetLength (1), image.DestinationCells.Height * cell.Height);
        result.Pixels = new Color [width, height];

        for (var x = 0; x < source.GetLength (0); x++)
        {
            Array.Copy (source, x * source.GetLength (1), result.Pixels, x * height, source.GetLength (1));
        }

        // The composite is emitted after text. Leave holes for glyphs and opaque
        // fills above the base image before adding the overlay's foreground pixels.
        result.RenderAfterText = true;
        if (contents is not null)
        {
            Rectangle bounds = image.DestinationCells;
            Rectangle visible = Rectangle.Intersect (bounds, new Rectangle (0, 0, contents.GetLength (1), contents.GetLength (0)));

            for (int row = visible.Top; row < visible.Bottom; row++)
            {
                for (int col = visible.Left; col < visible.Right; col++)
                {
                    if (OutputBase.IsRasterOwnedBlankCell (contents [row, col]))
                    {
                        continue;
                    }

                    int left = (col - bounds.Left) * cell.Width;
                    int top = (row - bounds.Top) * cell.Height;
                    for (int x = left; x < left + cell.Width; x++)
                    {
                        Array.Clear (result.Pixels, x * height + top, cell.Height);
                    }
                }
            }
        }

        // A prepared palette or cached payload describes only the original pixels.
        result.EncodedSixel = null;
        result.EncodedSixelHeight = null;
        result.PreparedSixelEncoder = null;
        result.Encoder = (image.PreparedSixelEncoder ?? image.Encoder)?.CopySettings ();

        return result;
    }

    private static void Blend (RasterImageCommand image, RasterImageCommand overlay, Rectangle part, Size cell)
    {
        Color [,] source = overlay.Pixels!;
        Color [,] target = image.Pixels!;
        int dx = (overlay.DestinationCells.X - image.DestinationCells.X) * cell.Width;
        int dy = (overlay.DestinationCells.Y - image.DestinationCells.Y) * cell.Height;
        int right = Math.Min (source.GetLength (0), (part.Right - overlay.DestinationCells.X) * cell.Width);
        int bottom = Math.Min (source.GetLength (1), (part.Bottom - overlay.DestinationCells.Y) * cell.Height);

        for (int x = (part.X - overlay.DestinationCells.X) * cell.Width; x < right; x++)
        {
            for (int y = (part.Y - overlay.DestinationCells.Y) * cell.Height; y < bottom; y++)
            {
                Color pixel = source [x, y];
                if (pixel.A == 0)
                {
                    continue;
                }

                ref Color background = ref target [x + dx, y + dy];
                background = pixel.A == 255 || background.A == 0 ? pixel : BlendPixel (pixel, background);
            }
        }
    }

    private static Color BlendPixel (Color front, Color back)
    {
        int foreground = front.A * 255;
        int background = back.A * (255 - front.A);
        int alpha = foreground + background;

        return new Color (Channel (front.R, back.R), Channel (front.G, back.G), Channel (front.B, back.B), (alpha + 127) / 255);

        int Channel (byte a, byte b) => (a * foreground + b * background + alpha / 2) / alpha;
    }
}
