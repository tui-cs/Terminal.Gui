// Codex - GPT-6

using Moq;
using UICatalog.Scenarios;

namespace UICatalogTests.Scenarios;

public class ImagesScenarioFireTests
{
    [Theory]
    [InlineData (false, false)]
    [InlineData (false, true)]
    [InlineData (true, false)]
    [InlineData (true, true)]
    public void StartFire_SwitchesRenderersAndKeepsRenderingOutsideModal (bool useKitty, bool withoutImageView)
    {
        using Images scenario = new ();
        RasterImageCommand? previousFrame = null;
        CheckBox renderer = null!;
        ImageView fireView = null!;
        ImageView background = null!;
        Terminal.Gui.App.Timeout fireTimer = null!;
        var framesDrawn = 0;
        var modalChecks = 0;
        Rectangle previousCover = Rectangle.Empty;
        using AnsiOutput output = new (_ => true);
        // Skip terminal capability queries at startup and supply fixed results for each case.
        output.IsLegacyConsole = true;
        ISizeMonitor sizeMonitor = Mock.Of<ISizeMonitor> (monitor => monitor.InitialSizeReceived == true);
        using ApplicationImpl app = new (new AnsiComponentFactory (output: output, sizeMonitor: sizeMonitor));
        app.Init ();
        output.IsLegacyConsole = false;
        output.CaptureOutput = true;
        DriverImpl driver = (DriverImpl)app.Driver!;
        driver.SetKittyGraphicsSupport (new () { IsSupported = useKitty, Resolution = new Size (1, 1) });
        driver.SetSixelSupport (new () { IsSupported = !useKitty, SupportsTransparency = true, Resolution = new Size (2, 8) });

        ConfigureScenario ();
        scenario.Run (app);

        Assert.Equal (4, framesDrawn);
        Assert.Equal (2, modalChecks);

        void ConfigureScenario ()
        {
            app.AddTimeout (TimeSpan.FromMilliseconds (10), () =>
                            {
                                Button startFire = app.TopRunnableView!.SubViews.OfType<Button> ().Single (button => button.Text.Contains ("Fire"));
                                renderer = app.TopRunnableView.SubViews.OfType<CheckBox> ().Single (box => box.Text == "_Without ImageView");
                                Assert.Equal (CheckState.UnChecked, renderer.Value);
                                fireView = Assert.Single (app.TopRunnableView.SubViews.OfType<ImageView> (), view => view.IsRasterOverlay);
                                Assert.False (fireView.Visible);
                                Assert.False (fireView.CanFocus);

                                // Keep a small raster under the flames, outside both dialog positions.
                                background = new ImageView
                                {
                                    X = 48,
                                    Y = Pos.AnchorEnd (),
                                    Width = 1,
                                    Height = 1,
                                    Image = new Color [1, 1] { { Color.Blue } }
                                };
                                app.TopRunnableView.Add (background);

                                if (withoutImageView)
                                {
                                    renderer.Value = CheckState.Checked;
                                }

                                // Render the scenario's own picture right away. In the background, it would only be ready
                                // before the test ends on a slow machine.
                                CheckBox asyncRendering = app.TopRunnableView.SubViews.OfType<CheckBox> ().Single (box => box.Text == "Async rendering");
                                asyncRendering.Value = CheckState.UnChecked;

                                Assert.Empty (FireTimers ());
                                startFire.InvokeCommand (Command.Accept);
                                fireTimer = Assert.Single (FireTimers ());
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
                                                                               .SingleOrDefault (image => image.RenderAfterText);

                                             if (frame is null || ReferenceEquals (frame, previousFrame))
                                             {
                                                 return;
                                             }

                                             // Sixel trims transparent rows until the flames reach this view.
                                             Point position = background.FrameToScreen ().Location;
                                             if (!frame.DestinationCells.Contains (position))
                                             {
                                                 return;
                                             }

                                             Assert.True (frame.Clip!.Contains (position.X, position.Y));

                                             // The picture in the hidden tab covers this position too, but it's clipped out.
                                             Assert.Single (driver.GetOutputBuffer ().GetRasterImages (),
                                                            image => !image.RenderAfterText
                                                                     && image.DestinationCells.Contains (position)
                                                                     && image.Clip!.Contains (position.X, position.Y));
                                             Assert.Contains (useKitty ? "\u001b_Ga=T" : "\u001bP0;", output.GetLastOutput ());

                                             // Kitty uses the simulation's pixel array directly. Each restart
                                             // must supply a new array even though the timer is unchanged.
                                             if (useKitty && framesDrawn is 2 or 3)
                                             {
                                                 Assert.NotSame (previousFrame!.Pixels, frame.Pixels);
                                             }

                                             previousFrame = frame;
                                             Assert.Equal (renderer.Value == CheckState.Checked, frame.Id == "UICatalog.Images.Fire");
                                             Assert.Equal (renderer.Value == CheckState.UnChecked, fireView.Visible);
                                             Assert.Equal (fireView.Visible, fireView.Image is not null);

                                             if (app.TopRunnableView is Dialog dialog)
                                             {
                                                 Rectangle covered = Rectangle.Intersect (frame.DestinationCells, dialog.Border.FrameToScreen ());
                                                 Assert.False (covered.IsEmpty);
                                                 Assert.NotNull (frame.Clip);
                                                 Assert.DoesNotContain (frame.Clip.GetRectangles (), rect => rect.IntersectsWith (covered));
                                                 Assert.Contains (frame.Clip.GetRectangles (), rect => rect.IntersectsWith (frame.DestinationCells));
                                                 modalChecks++;

                                                 if (modalChecks == 1)
                                                 {
                                                     previousCover = covered;
                                                     dialog.X = 22;

                                                     return;
                                                 }

                                                 Assert.False (previousCover.IntersectsWith (covered));
                                                 Assert.True (frame.Clip.Contains (previousCover.Left, previousCover.Bottom - 1));
                                                 app.RequestStop ();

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

                                             if (framesDrawn is 2 or 3)
                                             {
                                                 renderer.Value = renderer.Value == CheckState.Checked ? CheckState.UnChecked : CheckState.Checked;
                                                 Assert.Same (fireTimer, Assert.Single (FireTimers ()));
                                                 Assert.Null (fireView.Image);
                                                 Assert.DoesNotContain (driver.GetOutputBuffer ().GetRasterImages (), image => image.RenderAfterText);

                                                 return;
                                             }

                                             if (framesDrawn == 4)
                                             {
                                                 Button fireButton = app.TopRunnableView!.SubViews.OfType<Button> ().Single (button => button.Text.Contains ("Fire"));
                                                 app.Mouse.RaiseMouseEvent (new Mouse
                                                 {
                                                     ScreenPosition = fireButton.FrameToScreen ().Location,
                                                     Flags = MouseFlags.LeftButtonClicked
                                                 });
                                                 Assert.Equal ("Start _Fire", fireButton.Text);
                                                 Assert.Empty (FireTimers ());
                                                 Assert.False (fireView.Visible);
                                                 Assert.Null (fireView.Image);
                                                 Assert.DoesNotContain (driver.GetOutputBuffer ().GetRasterImages (),
                                                                        image => image.RenderAfterText);
                                                 app.RequestStop ();
                                             }
                                         };

            IEnumerable<Terminal.Gui.App.Timeout> FireTimers () =>
                app.TimedEvents!.Timeouts.Values.Where (timer => ReferenceEquals (timer.Callback?.Target, scenario));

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
