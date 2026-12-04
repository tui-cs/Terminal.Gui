// Codex - GPT-6

using UICatalog.Scenarios;

namespace UICatalogTests.Scenarios;

public class ImagesScenarioFireTests
{
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void StartFire_TogglesAndKeepsRenderingOutsideModal (bool useKitty)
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
            KittyGraphicsSupportResult kittySupport = new () { IsSupported = useKitty, Resolution = new Size (1, 1) };
            SixelSupportResult sixelSupport = new () { IsSupported = !useKitty, SupportsTransparency = true, Resolution = new Size (2, 8) };

            app.AddTimeout (TimeSpan.FromMilliseconds (10), () =>
                            {
                                // Startup probes can still publish results while the scenario is running.
                                driver.KittyGraphicsSupportChanged += (_, args) =>
                                                                      {
                                                                          if (!ReferenceEquals (args.NewValue, kittySupport))
                                                                          {
                                                                              driver.SetKittyGraphicsSupport (kittySupport);
                                                                          }
                                                                      };
                                driver.SixelSupportChanged += (_, args) =>
                                                              {
                                                                  if (!ReferenceEquals (args.NewValue, sixelSupport))
                                                                  {
                                                                      driver.SetSixelSupport (sixelSupport);
                                                                  }
                                                              };
                                driver.SetKittyGraphicsSupport (kittySupport);
                                driver.SetSixelSupport (sixelSupport);

                                Button startFire = app.TopRunnableView!.SubViews.OfType<Button> ().Single (button => button.Text.Contains ("Fire"));
                                startFire.InvokeCommand (Command.Accept);
                                Assert.Equal ("Stop _Fire", startFire.Text);

                                // Allow several fire timer ticks even if drawing a frame takes a long time in CI.
                                int remainingChecks = 30;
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
                                             if (app.TopRunnableView is Dialog dialog)
                                             {
                                                 Rectangle covered = Rectangle.Intersect (frame.DestinationCells, dialog.Border.FrameToScreen ());
                                                 Assert.False (covered.IsEmpty);
                                                 Assert.NotNull (frame.Clip);
                                                 Assert.DoesNotContain (frame.Clip.GetRectangles (), rect => rect.IntersectsWith (covered));
                                                 Assert.Contains (frame.Clip.GetRectangles (), rect => rect.IntersectsWith (frame.DestinationCells));
                                                 modalChecks++;

                                                 if (modalChecks == 2)
                                                 {
                                                     app.RequestStop ();
                                                 }

                                                 return;
                                             }

                                             framesDrawn++;

                                             if (framesDrawn == 1)
                                             {
                                                 if (!useKitty)
                                                 {
                                                     Rectangle window = app.TopRunnableView!.FrameToScreen ();
                                                     Assert.True (frame.DestinationCells.Top > window.Top);
                                                     Assert.Equal (window.Bottom, frame.DestinationCells.Bottom);
                                                     Assert.Equal (new Size (2, 8), frame.SixelCellPixelSize);
                                                     Assert.Equal (frame.DestinationCells.Height * 8 - 6, frame.Pixels!.GetLength (1));
                                                     Assert.False (frame.Encoder!.AvoidBottomScroll);
                                                 }

                                                 app.AddTimeout (TimeSpan.Zero, RunModal);

                                                 return;
                                             }

                                             if (framesDrawn == 2)
                                             {
                                                 Button fireButton = app.TopRunnableView!.SubViews.OfType<Button> ().Single (button => button.Text.Contains ("Fire"));
                                                 fireButton.InvokeCommand (Command.Accept);
                                                 Assert.Equal ("Start _Fire", fireButton.Text);
                                                 Assert.DoesNotContain (driver.GetOutputBuffer ().GetRasterImages (),
                                                                        image => image.Id == "UICatalog.Images.Fire");
                                                 app.RequestStop ();
                                             }
                                         };

            bool RunModal ()
            {
                using Dialog dialog = new ();
                dialog.Title = "Modal over fire";
                dialog.X = 0;
                dialog.Y = Pos.AnchorEnd ();
                dialog.Width = 20;
                dialog.Height = 6;
                dialog.ShadowStyle = ShadowStyles.None;
                app.Run (dialog);

                return false;
            }
        }
    }
}
