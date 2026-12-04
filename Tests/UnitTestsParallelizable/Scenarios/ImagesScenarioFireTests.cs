// Codex - GPT-6

using UICatalog.Scenarios;

namespace UICatalogTests.Scenarios;

public class ImagesScenarioFireTests
{
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void StartFire_PausesUnderModalAndResumesAfterClose (bool useKitty)
    {
        using Images scenario = new ();
        RasterImageCommand? previousFrame = null;
        var framesDrawn = 0;
        var modalChecks = 0;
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
        Assert.Equal (2, modalChecks);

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

                                             if (framesDrawn == 1)
                                             {
                                                 if (!useKitty)
                                                 {
                                                     Rectangle window = app.TopRunnableView!.FrameToScreen ();
                                                     Assert.True (frame.DestinationCells.Top > window.Top);
                                                     Assert.Equal (window.Bottom, frame.DestinationCells.Bottom);
                                                 }

                                                 app.AddTimeout (TimeSpan.Zero, RunModal);

                                                 return;
                                             }

                                             if (framesDrawn == 2)
                                             {
                                                 app.RequestStop ();
                                             }
                                         };

            bool RunModal ()
            {
                using Dialog dialog = new ();
                dialog.Title = "Modal over fire";
                app.AddTimeout (TimeSpan.FromMilliseconds (60), () =>
                                {
                                    Assert.DoesNotContain (driver.GetOutputBuffer ().GetRasterImages (),
                                                           image => image.Id == "UICatalog.Images.Fire");
                                    modalChecks++;

                                    if (modalChecks < 2)
                                    {
                                        return true;
                                    }

                                    app.RequestStop ();

                                    return false;
                                });
                app.Run (dialog);

                return false;
            }
        }
    }
}
