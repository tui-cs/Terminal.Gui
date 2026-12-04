// Codex - GPT-6

using UICatalog.Scenarios;

namespace UICatalogTests.Scenarios;

public class ImagesScenarioFireTests
{
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void StartFire_KeepsAdvancingRasterFramesAfterDraw (bool useKitty)
    {
        using Images scenario = new ();
        RasterImageCommand? previousFrame = null;
        var framesDrawn = 0;
        Application.InstanceInitialized += ConfigureScenario;

        try
        {
            scenario.Main ();
        }
        finally
        {
            Application.InstanceInitialized -= ConfigureScenario;
        }

        Assert.Equal (2, framesDrawn);

        void ConfigureScenario (object? _, Terminal.Gui.App.EventArgs<IApplication> e)
        {
            IApplication app = e.Value;
            DriverImpl driver = (DriverImpl)app.Driver!;

            app.AddTimeout (TimeSpan.FromMilliseconds (10), () =>
                            {
                                if (useKitty)
                                {
                                    driver.SetKittyGraphicsSupport (new () { IsSupported = true, Resolution = new Size (1, 1) });
                                }
                                else
                                {
                                    driver.SetSixelSupport (new () { IsSupported = true, SupportsTransparency = true, Resolution = new Size (1, 1) });
                                }

                                Button startFire = app.TopRunnableView!.SubViews.OfType<Button> ().Single (button => button.Text.Contains ("Fire"));
                                startFire.InvokeCommand (Command.Accept);

                                // Allow several fire timer ticks even if drawing a frame takes a long time in CI.
                                int remainingChecks = 10;
                                app.AddTimeout (TimeSpan.FromMilliseconds (30), () =>
                                                {
                                                    if (--remainingChecks > 0)
                                                    {
                                                        return true;
                                                    }

                                                    app.RequestStop ();

                                                    return false;
                                                });

                                return false;
                            });

            app.LayoutAndDrawComplete += (_, _) =>
                                         {
                                             RasterImageCommand? frame = driver.GetOutputBuffer ().GetRasterImages ()
                                                                               .SingleOrDefault (image => image.Id == "UICatalog.Images.Fire");

                                             if (frame is null || ReferenceEquals (frame, previousFrame))
                                             {
                                                 return;
                                             }

                                             previousFrame = frame;
                                             framesDrawn++;

                                             if (framesDrawn == 2)
                                             {
                                                 app.RequestStop ();
                                             }
                                         };
        }
    }
}
