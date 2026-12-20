namespace ViewsTests;

public class MandelbrotImageViewTests
{
    [Theory]
    [InlineData (true, true)]
    [InlineData (false, true)]
    [InlineData (false, false)]
    public void Auto_RendersCellsUntilRasterSupportIsPublished (bool kittySupported, bool sixelSupported)
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        DriverImpl driver = (DriverImpl)app.Driver!;
        SixelSupportResult sixel = new () { IsSupported = sixelSupported, Resolution = new Size (10, 20) };

        using Runnable runnable = new ();
        runnable.Width = 40;
        runnable.Height = 25;
        UICatalog.Scenarios.MandelbrotImageView imageView = new ();
        runnable.Add (imageView);
        app.Begin (runnable);

        imageView.UpdateRasterSupport (null, null);
        app.LayoutAndDraw ();

        Assert.True (imageView.IsCellRenderActive);
        Assert.NotNull (imageView.Image);
        Assert.Empty (driver.GetOutputBuffer ().GetRasterImages ());

        KittyGraphicsSupportResult kitty = new () { IsSupported = kittySupported, Resolution = new Size (8, 16) };
        driver.SetKittyGraphicsSupport (kitty);
        driver.SetSixelSupport (sixel);
        imageView.UpdateRasterSupport (sixel, kitty);
        app.LayoutAndDraw ();

        Assert.Equal (!kittySupported && !sixelSupported, imageView.IsCellRenderActive);
        Assert.Equal (kittySupported, imageView.IsKittyRasterActive);
        Assert.Equal (!kittySupported && sixelSupported, imageView.IsSixelRasterActive);

        if (!kittySupported && !sixelSupported)
        {
            Assert.Empty (driver.GetOutputBuffer ().GetRasterImages ());

            return;
        }

        Size expectedCellSize = kittySupported ? kitty.Resolution : sixel.Resolution;
        Assert.Equal (imageView.Viewport.Width * expectedCellSize.Width, imageView.LastPixelWidth);
        Assert.Equal (imageView.Viewport.Height * expectedCellSize.Height, imageView.LastPixelHeight);
        Assert.Single (driver.GetOutputBuffer ().GetRasterImages ());
    }
}
