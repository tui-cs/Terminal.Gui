#nullable enable
using System.Diagnostics;
using System.Reflection;
using System.Text;
using SkiaSharp;

namespace UICatalog.Scenarios;

[ScenarioMetadata ("Animation", "Demonstration of how to render animated images with threading.")]
[ScenarioCategory ("Threading")]
[ScenarioCategory ("Drawing")]
public class AnimationScenario : Scenario
{
    private ImageView? _imageView;

    public override void Main ()
    {
        using IApplication app = Application.Create ();
        app.Init ();

        using Window win = new ()
        {
            Title = GetQuitKeyAndName (),
            X = 0,
            Y = 0,
            Width = Dim.Fill (),
            Height = Dim.Fill ()
        };

        _imageView = new ImageView { Width = Dim.Fill (), Height = Dim.Fill ()! - 2 };

        win.Add (_imageView);

        var lbl = new Label { Y = Pos.AnchorEnd (), Text = "Image by Wikiscient" };
        win.Add (lbl);

        Link link = new ()
        {
            X = Pos.AnchorEnd (),
            Y = Pos.AnchorEnd (),
            Url = "https://commons.wikimedia.org/wiki/File:Spinning_globe.gif"
        };
        app.ToolTips!.SetToolTip (link, () => link.Url);
        win.Add (link);

        // Start the animation after the window is initialized
        win.Initialized += OnWinOnInitialized;

        app.Run (win);
    }

    private void OnWinOnInitialized (object? sender, EventArgs args)
    {
        DirectoryInfo dir;

        string assemblyLocation = Assembly.GetExecutingAssembly ().Location;

        if (!string.IsNullOrEmpty (assemblyLocation))
        {
            dir = new DirectoryInfo (Path.GetDirectoryName (assemblyLocation) ?? string.Empty);
        }
        else
        {
            dir = new DirectoryInfo (AppContext.BaseDirectory);
        }

        var f = new FileInfo (Path.Combine (dir.FullName, "Scenarios/AnimationScenario", "Spinning_globe_dark_small.gif"));

        if (!f.Exists)
        {
            Debug.WriteLine ($"Could not find {f.FullName}");
            MessageBox.ErrorQuery (_imageView?.App!, "Could not find gif", $"Could not find\n{f.FullName}", "Ok");

            return;
        }

        _imageView!.SetImage (f.FullName);

        Task.Run (() =>
                  {
                      while (_imageView?.App?.Initialized == true)
                      {
                          // When updating from a Thread/Task always use Invoke
                          _imageView?.App?.Invoke (_ =>
                                                   {
                                                       _imageView?.NextFrame ();
                                                       _imageView?.SetNeedsDraw ();
                                                   });

                          Task.Delay (100).Wait ();
                      }
                  });
    }

    // This is a C# port of https://github.com/andraaspar/bitmap-to-braille by Andraaspar

    /// <summary>Renders an image as unicode Braille.</summary>
    public class BitmapToBraille (int widthPixels, int heightPixels, Func<int, int, bool> pixelIsLit)
    {
        public const int CHAR_HEIGHT = 4;
        public const int CHAR_WIDTH = 2;

        private const string CHARS =
            " ⠁⠂⠃⠄⠅⠆⠇⡀⡁⡂⡃⡄⡅⡆⡇⠈⠉⠊⠋⠌⠍⠎⠏⡈⡉⡊⡋⡌⡍⡎⡏⠐⠑⠒⠓⠔⠕⠖⠗⡐⡑⡒⡓⡔⡕⡖⡗⠘⠙⠚⠛⠜⠝⠞⠟⡘⡙⡚⡛⡜⡝⡞⡟⠠⠡⠢⠣⠤⠥⠦⠧⡠⡡⡢⡣⡤⡥⡦⡧⠨⠩⠪⠫⠬⠭⠮⠯⡨⡩⡪⡫⡬⡭⡮⡯⠰⠱⠲⠳⠴⠵⠶⠷⡰⡱⡲⡳⡴⡵⡶⡷⠸⠹⠺⠻⠼⠽⠾⠿⡸⡹⡺⡻⡼⡽⡾⡿⢀⢁⢂⢃⢄⢅⢆⢇⣀⣁⣂⣃⣄⣅⣆⣇⢈⢉⢊⢋⢌⢍⢎⢏⣈⣉⣊⣋⣌⣍⣎⣏⢐⢑⢒⢓⢔⢕⢖⢗⣐⣑⣒⣓⣔⣕⣖⣗⢘⢙⢚⢛⢜⢝⢞⢟⣘⣙⣚⣛⣜⣝⣞⣟⢠⢡⢢⢣⢤⢥⢦⢧⣠⣡⣢⣣⣤⣥⣦⣧⢨⢩⢪⢫⢬⢭⢮⢯⣨⣩⣪⣫⣬⣭⣮⣯⢰⢱⢲⢳⢴⢵⢶⢷⣰⣱⣲⣳⣴⣵⣶⣷⢸⢹⢺⢻⢼⢽⢾⢿⣸⣹⣺⣻⣼⣽⣾⣿";

        public int HeightPixels { get; } = heightPixels;
        public Func<int, int, bool> PixelIsLit { get; } = pixelIsLit;
        public int WidthPixels { get; } = widthPixels;

        public string GenerateImage ()
        {
            var imageHeightChars = (int)Math.Ceiling ((double)HeightPixels / CHAR_HEIGHT);
            var imageWidthChars = (int)Math.Ceiling ((double)WidthPixels / CHAR_WIDTH);

            var result = new StringBuilder ();

            for (var y = 0; y < imageHeightChars; y++)
            {
                for (var x = 0; x < imageWidthChars; x++)
                {
                    int baseX = x * CHAR_WIDTH;
                    int baseY = y * CHAR_HEIGHT;

                    var charIndex = 0;
                    var value = 1;

                    for (var charX = 0; charX < CHAR_WIDTH; charX++)
                    {
                        for (var charY = 0; charY < CHAR_HEIGHT; charY++)
                        {
                            int bitmapX = baseX + charX;
                            int bitmapY = baseY + charY;

                            bool pixelExists = bitmapX < WidthPixels && bitmapY < HeightPixels;

                            if (pixelExists && PixelIsLit (bitmapX, bitmapY))
                            {
                                charIndex += value;
                            }

                            value *= 2;
                        }
                    }

                    result.Append (CHARS [charIndex]);
                }

                result.Append ('\n');
            }

            return result.ToString ().TrimEnd ();
        }
    }

    private class ImageView : View
    {
        private string? [] _brailleCache = [];
        private SKCodec? _codec;
        private int _currentFrame;
        private Rectangle _oldSize = Rectangle.Empty;
        public void NextFrame () => _currentFrame = (_currentFrame + 1) % _brailleCache.Length;

        protected override void Dispose (bool disposing)
        {
            if (disposing)
            {
                _codec?.Dispose ();
                _codec = null;
            }

            base.Dispose (disposing);
        }

        protected override bool OnDrawingContent (DrawContext? context)
        {
            int size = Math.Min (Viewport.Width, Viewport.Height) * BitmapToBraille.CHAR_HEIGHT;

            if (_codec is not { } codec || size <= 0)
            {
                return false;
            }

            if (_oldSize != Viewport)
            {
                Array.Clear (_brailleCache);
                _oldSize = Viewport;
            }

            string braille = _brailleCache [_currentFrame] ??= RenderFrame (codec, _currentFrame, size);
            string [] lines = braille.Split ('\n');

            for (var y = 0; y < lines.Length; y++)
            {
                string line = lines [y];

                for (var x = 0; x < line.Length; x++)
                {
                    AddRune (x, y, (Rune)line [x]);
                }
            }

            return true;
        }

        internal void SetImage (string path)
        {
            _codec?.Dispose ();
            _codec = SKCodec.Create (path) ?? throw new InvalidDataException ("Could not open animation.");
            _brailleCache = new string? [Math.Max (1, _codec.FrameCount)];
            _currentFrame = 0;

            SetNeedsDraw ();
        }

        private static string RenderFrame (SKCodec codec, int frameIndex, int size)
        {
            SKImageInfo info = new (codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
            using SKBitmap frame = new (info);
            // Let the codec reconstruct any prior frames required to composite this frame.
            SKCodecOptions options = new (frameIndex) { PriorFrame = -1 };
            SKCodecResult result = codec.GetPixels (info, frame.GetPixels (), frame.RowBytes, options);

            if (result != SKCodecResult.Success)
            {
                throw new InvalidDataException ($"Could not decode animation frame {frameIndex}: {result}.");
            }

            SKSamplingOptions sampling = new (SKCubicResampler.CatmullRom);
            using SKBitmap scaled = frame.Resize (new SKSizeI (size, size), sampling)
                                    ?? throw new InvalidOperationException ("Could not resize animation frame.");
            BitmapToBraille braille = new (scaled.Width, scaled.Height,
                                          (x, y) =>
                                          {
                                              SKColor pixel = scaled.GetPixel (x, y);

                                              return pixel.Alpha > 0 && pixel.Red + pixel.Green + pixel.Blue > 50;
                                          });

            return braille.GenerateImage ();
        }
    }
}
