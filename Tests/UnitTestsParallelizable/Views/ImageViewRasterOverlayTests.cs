// Codex - GPT-6
namespace ViewsTests;

public class ImageViewRasterOverlayTests
{
    [Theory]
    [InlineData (true)]
    [InlineData (false)]
    public void ReusedPixels_UpdateOneOverlay_AndClearRestoresText (bool kitty)
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        DriverImpl driver = (DriverImpl)app.Driver!;
        driver.SetKittyGraphicsSupport (new () { IsSupported = kitty, Resolution = new (2, 4) });
        driver.SetSixelSupport (new () { IsSupported = true, Resolution = new (2, 4), MaxPaletteColors = 64 });
        using Runnable target = new ();
        target.Width = 8;
        target.Height = 5;
        target.Text = "Text";
        SessionToken token = app.Begin (target)!;
        IOutputBuffer buffer = driver.GetOutputBuffer ();
        Color [,] pixels = new Color [3, 5];
        pixels [0, 0] = Color.Red;
        ImageView overlay = new () { IsRasterOverlay = true, Width = Dim.Fill (), Height = Dim.Fill (), Image = pixels };
        target.Add (overlay);
        app.LayoutAndDraw ();
        RasterImageCommand first = Assert.Single (buffer.GetRasterImages ());
        Assert.True (first.RenderAfterText);
        Assert.Equal (new Rectangle (0, 3, 2, 2), first.DestinationCells);
        string protocol = kitty ? "\u001b_Ga=T" : "\u001bP0;1;0q";
        Assert.Contains (protocol, driver.GetOutput ().GetLastOutput ());

        pixels [0, 0] = Color.Blue;
        overlay.Height = 2;
        overlay.Image = pixels;
        Assert.True (overlay.NeedsDraw);
        app.LayoutAndDraw ();
        RasterImageCommand next = Assert.Single (buffer.GetRasterImages ());
        Assert.NotSame (first, next);
        Assert.Equal (first.Id, next.Id);
        Assert.Equal (Point.Empty, next.DestinationCells.Location);
        Assert.Equal (Color.Blue, next.Pixels! [0, 0]);
        Assert.Contains (protocol, driver.GetOutput ().GetLastOutput ());

        overlay.Image = null;
        Assert.Empty (buffer.GetRasterImages ());
        Assert.True (overlay.NeedsDraw);
        app.LayoutAndDraw ();
        Assert.Contains ("Text", driver.ToString ());
        app.End (token);
    }

    [Fact]
    public void Overlay_WithoutRasterSupport_PreservesText ()
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        using Runnable target = new ();
        target.Text = "Text";
        target.Add (new ImageView { IsRasterOverlay = true, Width = 1, Height = 1, Image = new Color [1, 1] { { Color.Red } } });
        SessionToken token = app.Begin (target)!;
        app.LayoutAndDraw ();
        Assert.Empty (app.Driver!.GetOutputBuffer ().GetRasterImages ());
        Assert.Contains ("Text", app.Driver.ToString ());
        app.End (token);
    }

    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void Overlay_IncludesUnderlyingRasterForBothProtocols (bool kitty)
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        DriverImpl driver = (DriverImpl)app.Driver!;
        driver.SetKittyGraphicsSupport (new () { IsSupported = kitty, Resolution = new (1, 1) });
        driver.SetSixelSupport (new () { IsSupported = true, Resolution = new (1, 1), MaxPaletteColors = 64 });
        using Runnable target = new ();
        target.Width = 4;
        target.Height = 3;
        ImageView image = new () { Width = 1, Height = 1, Image = new Color [1, 1] { { Color.Blue } } };
        target.Add (image);
        target.Add (new ImageView { IsRasterOverlay = true, Width = Dim.Fill (), Height = 1, Image = new Color [2, 1] { { Color.Red }, { Color.Red } } });
        SessionToken token = app.Begin (target)!;
        app.LayoutAndDraw ();
        IReadOnlyList<RasterImageCommand> images = driver.GetOutputBuffer ().GetRasterImages ();
        Assert.Equal (2, images.Count);
        RasterImageCommand overlay = Assert.Single (images, command => command.RenderAfterText);
        Assert.True (overlay.Clip!.Contains (0, 0));
        Assert.True (overlay.Clip.Contains (1, 0));
        Assert.False (overlay.Clip.Contains (4, 0));
        Assert.True (overlay.RenderAfterText);

        app.End (token);
    }

    [Fact]
    public void Overlay_TracksVisibilityAndDisposal ()
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        DriverImpl driver = (DriverImpl)app.Driver!;
        driver.SetKittyGraphicsSupport (new () { IsSupported = true, Resolution = new (1, 1) });
        IOutputBuffer buffer = driver.GetOutputBuffer ();
        using Runnable root = new ();
        SessionToken token = app.Begin (root)!;

        ImageView target = new () { IsRasterOverlay = true };

        using (target)
        {
            target.Width = 3;
            target.Height = 2;
            root.Add (target);
            target.Image = new Color [1, 1] { { Color.Red } };
            app.LayoutAndDraw ();
            Assert.Single (buffer.GetRasterImages ());
            target.Visible = false;
            app.LayoutAndDraw ();
            Assert.Empty (buffer.GetRasterImages ());
            target.Visible = true;
            app.LayoutAndDraw ();
            Assert.Single (buffer.GetRasterImages ());
            root.Remove (target);
        }

        Assert.Empty (buffer.GetRasterImages ());
        app.End (token);
    }
}
