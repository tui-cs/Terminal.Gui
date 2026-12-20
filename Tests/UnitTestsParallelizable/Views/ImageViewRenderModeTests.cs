namespace ViewsTests;

public class ImageViewRenderModeTests
{
    // Codex - GPT-6
    [Theory]
    [InlineData (false, false)]
    [InlineData (false, true)]
    [InlineData (true, false)]
    [InlineData (true, true)]
    public void ChangingMode_RedrawsBetweenRasterAndCells (bool kitty, bool compatibilityProperty)
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        DriverImpl driver = (DriverImpl)app.Driver!;
        driver.SetKittyGraphicsSupport (new () { IsSupported = kitty, Resolution = new Size (2, 2) });
        driver.SetSixelSupport (new () { IsSupported = true, Resolution = new Size (2, 2) });
        driver.GetOutput ().UseKittyGraphics = kitty;

        using Runnable runnable = new () { Width = 4, Height = 4 };
        Color red = new (255, 0, 0);
        ImageView imageView = new () { Width = 2, Height = 2, Image = new Color [,] { { red, red }, { red, red } } };
        runnable.Add (imageView);
        app.Begin (runnable);
        app.LayoutAndDraw ();
        Assert.Single (driver.GetOutputBuffer ().GetRasterImages ());
        Assert.False (imageView.NeedsDraw);

        SetMode (imageView, false, compatibilityProperty);

        Assert.True (imageView.NeedsDraw);
        app.LayoutAndDraw ();
        Assert.Empty (driver.GetOutputBuffer ().GetRasterImages ());
        Rectangle viewport = imageView.ViewportToScreen ();
        Assert.Equal (red, driver.Contents! [viewport.Y, viewport.X].Attribute!.Value.Background);
        Assert.False (imageView.NeedsDraw);

        SetMode (imageView, true, compatibilityProperty);

        Assert.True (imageView.NeedsDraw);
        app.LayoutAndDraw ();
        Assert.Single (driver.GetOutputBuffer ().GetRasterImages ());
        Assert.False (imageView.NeedsDraw);
    }

    // Codex - GPT-6
    [Theory]
    [CombinatorialData]
    public void SettingSameMode_DoesNotRequestRedraw (bool mode, bool compatibilityProperty, bool backgroundRendering)
    {
        using ImageView imageView = new () { UseRasterGraphics = mode, UseBackgroundRendering = backgroundRendering };
        imageView.ClearNeedsDraw ();
        Assert.False (imageView.NeedsDraw);

        SetMode (imageView, mode, compatibilityProperty);

        Assert.False (imageView.NeedsDraw);
    }

    private static void SetMode (ImageView imageView, bool mode, bool compatibilityProperty)
    {
        if (compatibilityProperty)
        {
            imageView.UseSixel = mode;

            return;
        }

        imageView.UseRasterGraphics = mode;
    }
}
