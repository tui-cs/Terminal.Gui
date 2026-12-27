namespace Terminal.Gui.Views;

public partial class ImageView
{
    private Color [,]? _overlayCrop;

    // Draw after the other SubViews so their raster clips are available, while
    // the SuperView's clip still excludes windows and dialogs above it.
    private void DrawOverlay (object? _, DrawEventArgs args)
    {
        if (App?.Driver is not { } driver || SuperView is not { } target)
        {
            return;
        }

        if (!Visible || !UseRasterGraphics || _image is not { Length: > 0 } source
            || GetActiveResolution () is not { Width: > 0, Height: > 0 } resolution)
        {
            driver.GetOutputBuffer ().RemoveRasterImage (RasterImageId);

            return;
        }

        bool kitty = IsKittyGraphicsActive ();
        Rectangle frame = ViewportToScreen ();
        Color [,] pixels = kitty ? source : GetSixelOverlayPixels (source, resolution.Height);
        int width = (pixels.GetLength (0) + resolution.Width - 1) / resolution.Width;
        int height = (pixels.GetLength (1) + resolution.Height - 1) / resolution.Height;
        Rectangle destination = new (frame.X, frame.Bottom - height, width, height);
        IOutputBuffer buffer = driver.GetOutputBuffer ();
        Region? original = buffer.Clip;
        Region clip = original?.Clone () ?? new Region (driver.Screen);
        clip.Intersect (Rectangle.Intersect (frame, target.FrameToScreen ()));

        // The bottom band has already been reserved before cropping. Do not remove it
        // again from every fragment produced by clipping around a dialog.
        SixelEncoder? encoder = kitty ? null : SixelEncoder;

        if (encoder is { AvoidBottomScroll: true })
        {
            encoder = new SixelEncoder { Quantizer = encoder.Quantizer };
        }

        try
        {
            buffer.Clip = clip;
            buffer.AddRasterImage (new RasterImageCommand
            {
                Id = RasterImageId,
                Pixels = pixels,
                DestinationCells = destination,
                Encoder = encoder,
                SixelCellPixelSize = kitty ? null : resolution,
                KittyNativeCellPixelSize = kitty ? resolution : null,
                AlwaysRender = true,
                RenderAfterText = true
            });
        }
        finally
        {
            buffer.Clip = original;
        }
    }

    private Color [,] GetSixelOverlayPixels (Color [,] source, int pixelsPerRow)
    {
        int width = source.GetLength (0);
        int height = source.GetLength (1);
        int bottom = SixelEncoder?.GetPixelsHeight (source) ?? height;
        int top = 0;

        // Skip fully transparent cell rows above a bottom-aligned animation.
        while (top < bottom - 1)
        {
            int x = 0;

            while (x < width && source [x, top].A == 0)
            {
                x++;
            }

            if (x < width)
            {
                break;
            }

            top++;
        }

        top -= top % pixelsPerRow;

        int rows = bottom - top;

        if (rows == height)
        {
            return source;
        }

        if (_overlayCrop is null || _overlayCrop.GetLength (0) != width || _overlayCrop.GetLength (1) != rows)
        {
            _overlayCrop = new Color [width, rows];
        }

        for (int x = 0; x < width; x++)
        {
            Array.Copy (source, x * height + top, _overlayCrop, x * rows, rows);
        }

        return _overlayCrop;
    }
}
