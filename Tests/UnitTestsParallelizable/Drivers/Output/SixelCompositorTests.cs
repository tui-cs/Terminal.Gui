// Codex - GPT-6
using System.Text;
using UICatalog.Scenarios;

namespace DriverTests.Output;

[Collection ("Driver Tests")]
public class SixelCompositorTests
{
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void Overlay_PaintsAfterBorderAndText_WithoutErasingTransparentOrModalCells (bool overImage)
    {
        StringBuilder sent = new ();
        using AnsiOutput output = new (bytes =>
                                       {
                                           sent.Append (Encoding.UTF8.GetString (bytes));

                                           return true;
                                       });
        output.UseKittyGraphics = false;
        IOutputBuffer buffer = output.GetLastBuffer ()!;
        buffer.SetSize (4, 1);
        if (overImage)
        {
            buffer.AddRasterImage (new RasterImageCommand
            {
                Id = "background",
                Pixels = new Color [,] { { Color.Blue }, { Color.Blue }, { Color.Blue } },
                DestinationCells = new (0, 0, 3, 1),
                SixelCellPixelSize = new (1, 1)
            });
        }

        buffer.Move (0, 0);
        buffer.AddStr ("│ABM");
        buffer.Clip = new Region (new Rectangle (0, 0, 3, 1));
        buffer.AddRasterImage (new RasterImageCommand
        {
            Id = "overlay",
            Pixels = new Color [,] { { Color.Red }, { Color.Red }, { Color.None }, { Color.Red } },
            DestinationCells = new (0, 0, 4, 1),
            SixelCellPixelSize = new (1, 1),
            RenderAfterText = true
        });

        Verify (output.ToAnsi (buffer));
        output.Write (buffer);
        Verify (sent.ToString ());
        Assert.Equal ("│", buffer.Contents! [0, 0].Grapheme);
        Assert.Equal ("A", buffer.Contents [0, 1].Grapheme);

        sent.Clear ();
        buffer.RemoveRasterImage ("overlay");
        output.Write (buffer);
        Assert.Contains ("│AB", sent.ToString ());
        Assert.DoesNotContain ("\u001b[39m\u001b[49m ", sent.ToString ());

        void Verify (string data)
        {
            int text = data.IndexOf ("│ABM", StringComparison.Ordinal);
            int raster = data.IndexOf ("\u001bP0;1;0q\"1;1;3;1", StringComparison.Ordinal);
            Assert.True (text >= 0 && raster > text);
            string beforeRaster = data [text..raster];
            Assert.Contains ("\u001b[1;1H\u001b[39m\u001b[49m ", beforeRaster);
            Assert.Contains ("\u001b[1;2H\u001b[39m\u001b[49m ", beforeRaster);
            Assert.DoesNotContain ("\u001b[1;3H\u001b[39m\u001b[49m ", data);
            Assert.DoesNotContain ("\u001b[1;4H\u001b[39m\u001b[49m ", data);
        }
    }

    [Fact]
    public void Fire_UsesPreparedColorsInsteadOfRunningMedianCutForEachFrame ()
    {
        Color [,] card = ImagesTestCard.Create (128, 80);
        SixelEncoder encoder = new ();
        encoder.Quantizer.PaletteBuildingAlgorithm = new MedianCutPaletteBuilder ();
        encoder.Quantizer.BuildPalette (card);
        Color [] original = [.. encoder.Quantizer.Palette];
        DoomFire fire = new (130, 80);
        SixelEncoder animation = new ();
        animation.Quantizer.PaletteBuildingAlgorithm = new ConstPalette (fire.Palette);
        RasterImageCommand image = new ()
        {
            DestinationCells = new (0, 0, 13, 4),
            SixelCellPixelSize = new (10, 20),
            Pixels = card,
            PreparedSixelEncoder = encoder
        };
        RasterImageCommand overlay = new ()
        {
            DestinationCells = image.DestinationCells,
            SixelCellPixelSize = image.SixelCellPixelSize,
            RenderAfterText = true,
            Pixels = fire.GetFirePixels (),
            Encoder = animation
        };

        fire.AdvanceFrame ();
        RasterImageCommand combined = SixelCompositor.Compose ([image, overlay]) [0];
        Assert.NotNull (combined.PreparedSixelEncoder);
        Assert.NotSame (encoder, combined.PreparedSixelEncoder);
        Assert.Contains (fire.Palette [36], combined.PreparedSixelEncoder.Quantizer.Palette);
        Assert.True (combined.PreparedSixelEncoder.Quantizer.Palette.Count <= 256);
        Assert.Equal (original, encoder.Quantizer.Palette);

        string encoded = combined.PreparedSixelEncoder.EncodeWithPreparedPalette (combined.Pixels!);
        Assert.Contains ("\u001bP", encoded);
    }

    [Fact]
    public void Overlay_BlendsOnlyVisiblePixels_AndPreservesBothSources ()
    {
        Color blue = new (0, 0, 255);
        Color red = new (255, 0, 0);
        Color half = new (255, 0, 0, 128);
        RasterImageCommand image = new ()
        {
            Id = "image",
            Pixels = new Color [,] { { blue }, { blue }, { blue }, { blue }, { blue } },
            DestinationCells = new (1, 2, 3, 1),
            SixelCellPixelSize = new (2, 1),
            Clip = new Region (new Rectangle (2, 2, 2, 1))
        };
        RasterImageCommand overlay = new ()
        {
            Id = "overlay",
            RenderAfterText = true,
            Pixels = new Color [,] { { red }, { red }, { half }, { Color.None }, { red }, { red }, { red } },
            DestinationCells = new (1, 2, 4, 1),
            SixelCellPixelSize = new (2, 1),
            Clip = new Region (new Rectangle (1, 2, 3, 1))
        };

        IReadOnlyList<RasterImageCommand> frame = SixelCompositor.Compose ([image, overlay]);
        Color [,] pixels = frame [0].Pixels!;
        Assert.Equal (blue, pixels [0, 0]);
        Assert.Equal (new Color (128, 0, 127), pixels [2, 0]);
        Assert.Equal (blue, pixels [3, 0]);
        Assert.Equal (red, pixels [4, 0]);
        Assert.Equal (red, pixels [5, 0]); // Partial final cell of the original image.
        Assert.True (frame [1].Clip!.Contains (1, 2));
        Assert.False (frame [1].Clip!.Contains (2, 2));
        Assert.False (frame [1].Clip!.Contains (4, 2));
        Assert.True (overlay.Clip.Contains (2, 2));
        Assert.Equal (blue, image.Pixels [2, 0]);
        Assert.Equal (half, overlay.Pixels [2, 0]);
    }

    [Fact]
    public void Write_And_ToAnsi_CombineOnce_ThenRestoreCachedImageAfterMoveAndRemoval ()
    {
        using AnsiOutput output = new ();
        output.UseKittyGraphics = false;
        IOutputBuffer buffer = output.GetLastBuffer ()!;
        buffer.SetSize (4, 1);
        Color red = new (255, 0, 0);
        Color blue = new (0, 0, 255);
        Color [,] pixels = { { blue }, { blue } };
        SixelEncoder encoder = new ();
        string original = encoder.EncodeSixel (pixels);
        RasterImageCommand image = new ()
        {
            Id = "base",
            DestinationCells = new (0, 0, 2, 1),
            SixelCellPixelSize = new (1, 1),
            EncodedSixel = original,
            PreparedSixelEncoder = encoder,
            Pixels = pixels
        };
        buffer.AddRasterImage (image);
        output.Write (buffer);
        Assert.Contains (original, output.GetLastOutput ());

        AddOverlay (1);
        string blended = new SixelEncoder ().EncodeSixel (new Color [,] { { blue }, { red } });
        VerifyCombined (output.ToAnsi (buffer));
        output.Write (buffer);
        VerifyCombined (output.GetLastOutput ());
        Assert.Same (pixels, image.Pixels);
        Assert.Equal (original, encoder.EncodeWithPreparedPalette (pixels));

        AddOverlay (3);
        output.Write (buffer);
        Assert.Contains (original, output.GetLastOutput ());
        AddOverlay (1);
        output.Write (buffer);
        VerifyCombined (output.GetLastOutput ());
        buffer.RemoveRasterImage ("overlay");
        output.Write (buffer);
        Assert.Contains (original, output.GetLastOutput ());

        void AddOverlay (int x) =>
            buffer.AddRasterImage (new RasterImageCommand
            {
                Id = "overlay",
                RenderAfterText = true,
                Pixels = new Color [,] { { red } },
                DestinationCells = new (x, 0, 1, 1),
                SixelCellPixelSize = new (1, 1)
            });

        void VerifyCombined (string ansi)
        {
            Assert.Contains (blended, ansi);
            Assert.Equal (1, ansi.Split ("\u001bP").Length - 1);
        }
    }
}
