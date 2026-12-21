#nullable enable

using SkiaSharp;

// ReSharper disable AccessToDisposedClosure

namespace UICatalog.Scenarios;

[ScenarioMetadata ("Images", "Demonstration of cell and raster image rendering with runtime capability detection.")]
[ScenarioCategory ("Colors")]
[ScenarioCategory ("Drawing")]
public class Images : Scenario
{
    private const string FIRE_RASTER_IMAGE_ID = "UICatalog.Images.Fire";
    private const int RASTER_PROTOCOL_AUTO = 0;
    private const int RASTER_PROTOCOL_KITTY = 1;
    private const int RASTER_PROTOCOL_SIXEL = 2;

    private IApplication _app = null!;
    private ImageView _cellImageView = null!;
    private CheckBox _cbUseRasterGraphics = null!;
    private Label _cellStatus = null!;
    private Label _driverStatus = null!;
    private DoomFire? _fire;
    private ImageView _fireImageView = null!;
    private SixelEncoder _fireEncoder = new ();
    private int _fireFrameCounter;
    private object? _fireTimer;
    private bool _withoutImageView;
    private bool _isDisposed;
    private Label _kittyStatus = null!;
    private KittyGraphicsSupportResult? _kittyGraphicsSupportResult;
    private OptionSelector _osDistanceAlgorithm = null!;
    private OptionSelector _osPaletteBuilder = null!;
    private OptionSelector _osRasterProtocol = null!;
    private NumericUpDown _popularityThreshold = null!;
    private NumericUpDown _pxX = null!;
    private NumericUpDown _pxY = null!;
    private ImageView _rasterImageView = null!;
    private View _rasterSettings = null!;
    private Label _selectedStatus = null!;
    private Label _sixelStatus = null!;
    private SixelSupportResult? _sixelSupportResult;
    private View _tabRaster = null!;
    private Window _win = null!;
    private Size _winSize;

    public override void Main ()
    {
        using IApplication app = Application.Create ();
        app.Init ();

        Run (app);
    }

    internal void Run (IApplication app)
    {
        IDriver driver = app.Driver ?? throw new InvalidOperationException ("The application driver was not initialized.");
        _app = app;

        _win = new ImagesWindow (this) { Title = $"{Application.GetDefaultKey (Command.Quit)} to Quit - Scenario: {GetName ()}" };

        View tabCell = new () { Title = "_Cell renderer", Width = Dim.Fill (), Height = Dim.Fill () };
        _tabRaster = new View { Title = "_Raster graphics", Width = Dim.Fill (), Height = Dim.Fill () };

        FrameView capabilityMatrix = BuildCapabilityMatrix ();
        _win.Add (capabilityMatrix);

        _cbUseRasterGraphics = new CheckBox { Y = Pos.Bottom (capabilityMatrix), Value = CheckState.Checked, Text = "Use raster ImageView" };
        _cbUseRasterGraphics.ValueChanging += (_, evt) => SetUseRasterGraphics (evt.NewValue == CheckState.Checked);
        _win.Add (_cbUseRasterGraphics);

        bool canTrueColor = driver.SupportsTrueColor;

        CheckBox cbUseTrueColor = new ()
        {
            X = Pos.Right (_cbUseRasterGraphics) + 2,
            Y = Pos.Top (_cbUseRasterGraphics),
            Value = !Driver.Force16Colors ? CheckState.Checked : CheckState.UnChecked,
            Enabled = canTrueColor,
            Text = "Use true color"
        };

        cbUseTrueColor.ValueChanging += (_, evt) =>
                                        {
                                            Driver.Force16Colors = evt.NewValue == CheckState.UnChecked;
                                            UpdateRasterCapabilityMatrix ();
                                        };
        _win.Add (cbUseTrueColor);

        CheckBox cbUseBackgroundRendering = new ()
        {
            X = Pos.Right (cbUseTrueColor) + 2,
            Y = Pos.Top (cbUseTrueColor),
            Value = CheckState.Checked,
            Text = "Async rendering"
        };
        cbUseBackgroundRendering.ValueChanging += (_, evt) => SetBackgroundRendering (evt.NewValue == CheckState.Checked);
        _win.Add (cbUseBackgroundRendering);

        CheckBox cbExactKittySizing = new ()
        {
            X = Pos.Right (cbUseBackgroundRendering) + 2,
            Y = Pos.Top (cbUseBackgroundRendering),
            Value = CheckState.Checked,
            Text = "Exact Kitty sizing"
        };
        cbExactKittySizing.ValueChanged += (_, evt) => _rasterImageView.IgnorePrescaledKittyGraphics = evt.NewValue != CheckState.Checked;
        _win.Add (cbExactKittySizing);

        Label protocolLabel = new () { Y = Pos.Bottom (_cbUseRasterGraphics), Text = "Raster protocol:" };

        _osRasterProtocol = new OptionSelector
        {
            X = Pos.Right (protocolLabel) + 1,
            Y = Pos.Top (protocolLabel),
            Orientation = Orientation.Horizontal,
            Labels = ["Auto", "Kitty", "Sixel"],
            Values = [RASTER_PROTOCOL_AUTO, RASTER_PROTOCOL_KITTY, RASTER_PROTOCOL_SIXEL],
            Value = RASTER_PROTOCOL_AUTO
        };
        _osRasterProtocol.ValueChanged += (_, _) => ApplyRasterProtocolSelection ();
        _win.Add (protocolLabel, _osRasterProtocol);

        Button btnOpenImage = new () { Y = Pos.Bottom (_osRasterProtocol), Text = "_Open Image" };
        _win.Add (btnOpenImage);

        Button btnStartFire = new () { X = Pos.Right (btnOpenImage), Y = Pos.Top (btnOpenImage), Text = "Start _Fire" };
        btnStartFire.Accepting += (_, _) => ToggleFire (btnStartFire);
        _win.Add (btnStartFire);

        CheckBox withoutImageView = new ()
        {
            X = Pos.Right (btnStartFire) + 1,
            Y = Pos.Top (btnStartFire),
            Text = "_Without ImageView",
            Value = CheckState.UnChecked
        };
        withoutImageView.ValueChanged += (_, e) => SetFireRenderer (e.NewValue == CheckState.Checked);
        _win.Add (withoutImageView);

        Tabs tabs = new () { Y = Pos.Bottom (btnOpenImage), Width = Dim.Fill (), Height = Dim.Fill () };
        BuildCellTab (tabCell);
        BuildRasterTab (_tabRaster);
        tabs.Add (tabCell, _tabRaster);

        LoadDefaultImage ();

        btnOpenImage.Accepting += OpenImage;

        _win.Add (tabs);

        // Cover the window border as well as the content, just like the direct raster version.
        _fireImageView = new ImageView
        {
            IsRasterOverlay = true,
            Visible = false,
            X = Pos.Func (_ => -_win.GetAdornmentsThickness ().Left),
            Y = Pos.Func (_ => -_win.GetAdornmentsThickness ().Top),
            Width = Dim.Func (_ => _win.Frame.Width),
            Height = Dim.Func (_ => _win.Frame.Height)
        };
        _win.Add (_fireImageView);

        _win.SubViewsLaidOut += Win_SubViewsLaidOut;
        _win.Initialized += (_, _) => UpdateRasterSupportState (driver.SixelSupport, driver.KittyGraphicsSupport);
        driver.SixelSupportChanged += Driver_SixelSupportChanged;
        driver.KittyGraphicsSupportChanged += Driver_KittyGraphicsSupportChanged;

        try
        {
            app.Run (_win);
        }
        finally
        {
            driver.SixelSupportChanged -= Driver_SixelSupportChanged;
            driver.KittyGraphicsSupportChanged -= Driver_KittyGraphicsSupportChanged;
            if (_fireTimer is { } timer)
            {
                app.RemoveTimeout (timer);
                _fireTimer = null;
            }

            driver.GetOutputBuffer ().RemoveRasterImage (FIRE_RASTER_IMAGE_ID);
            _win.Dispose ();
        }
    }

    /// <inheritdoc/>
    protected override void Dispose (bool disposing)
    {
        base.Dispose (disposing);
        _isDisposed = true;
    }

    private bool AdvanceFireTimerCallback ()
    {
        if (_isDisposed)
        {
            return false;
        }

        if (_fire is null)
        {
            return false;
        }

        _fire.AdvanceFrame ();
        _fireFrameCounter++;

        // Control frame rate by adjusting this. Lower number means more FPS.
        if (_fireFrameCounter % 2 == 0)
        {
            PresentFireFrame ();
        }

        return true;
    }

    private void SetFireRenderer (bool withoutImageView)
    {
        if (_fire is not null)
        {
            ClearFireFrame ();
        }

        _withoutImageView = withoutImageView;

        if (_fire is null)
        {
            return;
        }

        GenerateRasterFire (false);
    }

    private void ClearFireFrame ()
    {
        if (_withoutImageView)
        {
            _app.Driver?.GetOutputBuffer ().RemoveRasterImage (FIRE_RASTER_IMAGE_ID);
            _win.SetNeedsDraw ();

            return;
        }

        _fireImageView.Image = null;
        _fireImageView.Visible = false;
    }

    private void PresentFireFrame ()
    {
        if (_withoutImageView)
        {
            _win.SetNeedsDraw ();

            return;
        }

        _fireImageView.SixelEncoder = _fireEncoder;
        _fireImageView.Image = _fire!.GetFirePixels ();
        _fireImageView.Visible = true;
    }

    private void DrawFire ()
    {
        if (!_withoutImageView || _fire is not { } fire || _fireFrameCounter < 2 || _app.Driver is not { } driver)
        {
            return;
        }

        Color [,] pixels = fire.GetFirePixels ();
        Size resolution = GetPreferredRasterResolution ();
        bool useSixel = IsSixelRasterPath ();

        if (useSixel)
        {
            // Reserve the bottom band before clipping so interior fragments keep all their rows.
            pixels = fire.GetFirePixels (resolution.Height, GetSixelFireHeight (pixels.GetLength (1)));
        }

        RasterImageCommand command = new ()
        {
            Id = FIRE_RASTER_IMAGE_ID,
            Pixels = pixels,
            DestinationCells = GetFireDestinationCells (pixels, resolution),
            Encoder = useSixel ? _fireEncoder : null,
            SixelCellPixelSize = useSixel ? resolution : null,
            AlwaysRender = true,
            RenderAfterText = true
        };

        driver.GetOutputBuffer ().AddRasterImage (command);
    }

    private void ApplyRasterProtocolSelection ()
    {
        if (_app.Driver?.GetOutput () is { } output)
        {
            output.UseKittyGraphics = ShouldUseKittyGraphics ();
        }

        if (_rasterImageView.Image is { } image)
        {
            UpdateRasterImage (image);
        }

        if (_fire is not null)
        {
            GenerateRasterFire (false);
        }

        UpdateRasterCapabilityMatrix ();
    }

    private FrameView BuildCapabilityMatrix ()
    {
        FrameView matrix = new () { Title = "Raster Capability Matrix", Width = Dim.Fill (), Height = 7, CanFocus = false };

        _driverStatus = new Label { Y = 0, Width = Dim.Fill () };
        Label header = new () { Y = 1, Width = Dim.Fill (), Text = "Renderer       Available   Resolution       Notes" };
        _cellStatus = new Label { Y = 2, Width = Dim.Fill () };
        _kittyStatus = new Label { Y = 3, Width = Dim.Fill () };
        _sixelStatus = new Label { Y = 4, Width = Dim.Fill () };
        _selectedStatus = new Label { Y = 5, Width = Dim.Fill () };

        matrix.Add (_driverStatus, header, _cellStatus, _kittyStatus, _sixelStatus, _selectedStatus);

        return matrix;
    }

    private void ToggleFire (Button button)
    {
        if (_fire is not null)
        {
            _fire = null;
            if (_fireTimer is { } timer)
            {
                _app.RemoveTimeout (timer);
                _fireTimer = null;
            }

            ClearFireFrame ();
            button.Text = "Start _Fire";

            return;
        }

        if (!IsRasterAvailable ())
        {
            MessageBox.ErrorQuery (_app, "Raster Graphics Not Available", "This terminal did not report Kitty graphics or Sixel support.", "Ok");

            return;
        }

        if (IsSixelRasterPath () && _sixelSupportResult is not { SupportsTransparency: true })
        {
            if (MessageBox.Query (_app,
                                  "Transparency Not Supported",
                                  "It looks like your terminal does not support transparent Sixel backgrounds. Do you want to try anyway?",
                                  "Yes",
                                  "No")
                != 0)
            {
                return;
            }
        }

        _winSize = _win.Viewport.Size;

        GenerateRasterFire (true);
        button.Text = "Stop _Fire";
    }

    private void BuildCellTab (View tabCell)
    {
        _cellImageView = new ImageView
        {
            BorderStyle = LineStyle.Dotted,
            Width = 30,
            Height = 10,
            CanFocus = true,
            Arrangement = ViewArrangement.Resizable,
            UseRasterGraphics = false,
            UseBackgroundRendering = true,
            Title = "Cell ImageView"
        };

        tabCell.Add (_cellImageView);
    }

    private void BuildRasterTab (View tabRaster)
    {
        _rasterSettings = new View { X = Pos.AnchorEnd (), Width = Dim.Auto (), Height = Dim.Auto (), CanFocus = true };

        _rasterImageView = new ImageView
        {
            CanFocus = true,
            Width = Dim.Fill (to: _rasterSettings),
            Height = 10,
            BorderStyle = LineStyle.Dotted,
            UseRasterGraphics = true,
            UseBackgroundRendering = true,
            Title = "Raster ImageView"
        };

        Label lblPxX = new () { Y = 0, Text = "Fire pixels/Col:" };
        _pxX = new NumericUpDown { X = Pos.Right (lblPxX), Y = 0, Value = GetDefaultFirePixelsPerColumn () };

        Label lblPxY = new () { X = lblPxX.X, Y = Pos.Bottom (_pxX), Text = "Fire pixels/Row:" };
        _pxY = new NumericUpDown { X = Pos.Right (lblPxY), Y = Pos.Bottom (_pxX), Value = GetDefaultFirePixelsPerRow () };

        Label paletteLabel = new () { Text = "Sixel Palette Builder", Width = Dim.Auto (), Y = Pos.Bottom (_pxY) + 1 };
        _osPaletteBuilder = new OptionSelector { Labels = ["Popularity", "Median Cut"], Y = Pos.Bottom (paletteLabel), Value = 1 };

        _popularityThreshold = new NumericUpDown { X = Pos.Right (_osPaletteBuilder) + 1, Y = Pos.Top (_osPaletteBuilder), Value = 8 };

        Label lblPopThreshold = new () { Text = "(threshold)", X = Pos.Right (_popularityThreshold), Y = Pos.Top (_popularityThreshold) };

        Label distanceLabel = new () { Text = "Sixel Color Distance", Width = Dim.Auto (), Y = Pos.Bottom (_osPaletteBuilder) + 1 };
        _osDistanceAlgorithm = new OptionSelector { Labels = ["Euclidean", "CIE76"], Y = Pos.Bottom (distanceLabel) };

        _rasterSettings.Add (lblPxX);
        _rasterSettings.Add (_pxX);
        _rasterSettings.Add (lblPxY);
        _rasterSettings.Add (_pxY);
        _rasterSettings.Add (paletteLabel);
        _rasterSettings.Add (_osPaletteBuilder);
        _rasterSettings.Add (distanceLabel);
        _rasterSettings.Add (_osDistanceAlgorithm);
        _rasterSettings.Add (_popularityThreshold);
        _rasterSettings.Add (lblPopThreshold);

        tabRaster.Add (_rasterImageView, _rasterSettings);
    }

    private void Driver_KittyGraphicsSupportChanged (object? sender, ValueChangedEventArgs<KittyGraphicsSupportResult?> e) =>
        UpdateRasterSupportState (_app.Driver?.SixelSupport, e.NewValue);

    private void Driver_SixelSupportChanged (object? sender, ValueChangedEventArgs<SixelSupportResult?> e) =>
        UpdateRasterSupportState (e.NewValue, _app.Driver?.KittyGraphicsSupport);

    private void GenerateRasterFire (bool addTimeout)
    {
        int pixelsPerColumn = Math.Max (1, _pxX.Value);
        int pixelsPerRow = Math.Max (1, _pxY.Value);
        Size fireCellSize = GetFireTargetCellSize ();
        _fire = new DoomFire (fireCellSize.Width * pixelsPerColumn, fireCellSize.Height * pixelsPerRow);
        _fireEncoder = new SixelEncoder { AvoidBottomScroll = !_withoutImageView };

        if (_sixelSupportResult is { } sixel)
        {
            _fireEncoder.Quantizer.MaxColors = Math.Min (_fireEncoder.Quantizer.MaxColors, sixel.MaxPaletteColors);
        }

        _fireEncoder.Quantizer.PaletteBuildingAlgorithm = new ConstPalette (_fire.Palette);

        _fireFrameCounter = 0;

        if (addTimeout)
        {
            _fireTimer = _app.AddTimeout (TimeSpan.FromMilliseconds (30), AdvanceFireTimerCallback);
        }
    }

    private Size GetFireTargetCellSize ()
    {
        Size frameSize = _win.Frame.Size;

        return new Size (Math.Max (1, frameSize.Width), Math.Max (1, frameSize.Height));
    }

    private static int GetSixelFireHeight (int height) => height > 6 ? height - 6 : height;

    private Rectangle GetFireDestinationCells (Color [,] pixels, Size resolution)
    {
        Rectangle frameScreen = _win.FrameToScreen ();
        int pixelWidth = pixels.GetLength (0);
        int pixelHeight = pixels.GetLength (1);
        int width = (pixelWidth + resolution.Width - 1) / resolution.Width;
        int height = (pixelHeight + resolution.Height - 1) / resolution.Height;

        return new Rectangle (frameScreen.X, Math.Max (frameScreen.Y, frameScreen.Bottom - height), width, height);
    }

    private int GetDefaultFirePixelsPerColumn () => Math.Max (1, GetPreferredRasterResolution ().Width);

    private int GetDefaultFirePixelsPerRow () => Math.Max (1, GetPreferredRasterResolution ().Height);

    private IColorDistance GetDistanceAlgorithm ()
    {
        switch (_osDistanceAlgorithm.Value)
        {
            case 0: return new EuclideanColorDistance ();

            case 1: return new CIE76ColorDistance ();

            default: throw new ArgumentOutOfRangeException ();
        }
    }

    private IPaletteBuilder GetPaletteBuilder ()
    {
        switch (_osPaletteBuilder.Value)
        {
            case 0: return new PopularityPaletteWithThreshold (GetDistanceAlgorithm (), _popularityThreshold.Value);

            case 1: return new MedianCutPaletteBuilder ();

            default: throw new ArgumentOutOfRangeException ();
        }
    }

    private Size GetPreferredRasterResolution ()
    {
        if (ShouldUseKittyGraphics () && _kittyGraphicsSupportResult is { IsSupported: true } kitty)
        {
            return kitty.Resolution;
        }

        if (_sixelSupportResult is { IsSupported: true } sixel)
        {
            return sixel.Resolution;
        }

        if (_kittyGraphicsSupportResult is { } detectedKitty)
        {
            return detectedKitty.Resolution;
        }

        if (_sixelSupportResult is { } detectedSixel)
        {
            return detectedSixel.Resolution;
        }

        return new Size (10, 20);
    }

    private bool IsImageViewKittyActive (bool rasterEnabled) => rasterEnabled && ShouldUseKittyGraphics ();

    private bool IsRasterAvailable () => _kittyGraphicsSupportResult is { IsSupported: true } || _sixelSupportResult is { IsSupported: true };

    private bool IsImageViewSixelActive (bool rasterEnabled) => rasterEnabled && !ShouldUseKittyGraphics () && _sixelSupportResult is { IsSupported: true };

    private bool IsSixelRasterPath () => !ShouldUseKittyGraphics () && _sixelSupportResult is { IsSupported: true };

    private void LoadDefaultImage ()
    {
        Color [,] image = ImagesTestCard.Create (ImagesTestCard.DEFAULT_WIDTH, ImagesTestCard.DEFAULT_HEIGHT);
        _cellImageView.Image = image;
        UpdateRasterImage (image);
    }

    private void LoadImage (string path, bool showError)
    {
        Color [,] image;

        try
        {
            using SKCodec codec = SKCodec.Create (path) ?? throw new InvalidDataException ("Unsupported or invalid image.");
            SKImageInfo info = new (codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
            using SKBitmap bitmap = SKBitmap.Decode (codec, info) ?? throw new InvalidDataException ("Could not decode image.");
            image = ConvertToColorArray (bitmap);
        }
        catch (Exception ex)
        {
            if (showError)
            {
                MessageBox.ErrorQuery (_app, "Could not open file", ex.Message, "Ok");
            }

            return;
        }

        _cellImageView.Image = image;
        UpdateRasterImage (image);
    }

    public static Color [,] ConvertToColorArray (SKBitmap image)
    {
        int width = image.Width;
        int height = image.Height;
        Color [,] colors = new Color [width, height];

        for (var x = 0; x < width; x++)
        {
            for (var y = 0; y < height; y++)
            {
                SKColor pixel = image.GetPixel (x, y);
                colors [x, y] = new Color (pixel.Red, pixel.Green, pixel.Blue);
            }
        }

        return colors;
    }

    private void OpenImage (object? sender, CommandEventArgs e)
    {
        OpenDialog ofd = new () { Title = "Open Image", AllowsMultipleSelection = false };
        _app.Run (ofd);

        if (ofd.Canceled)
        {
            ofd.Dispose ();

            return;
        }

        string path = ofd.FilePaths [0];

        ofd.Dispose ();

        if (string.IsNullOrWhiteSpace (path))
        {
            return;
        }

        if (!File.Exists (path))
        {
            return;
        }

        string? directoryName = Path.GetDirectoryName (path);

        if (!string.IsNullOrEmpty (directoryName))
        {
            Directory.SetCurrentDirectory (Path.GetFullPath (directoryName));
        }

        LoadImage (path, true);
        _app.LayoutAndDraw ();
    }

    private static string ProtocolState (bool? isSupported) =>
        isSupported switch
        {
            true => "yes",
            false => "no",
            _ => "detecting"
        };

    private static string Row (string renderer, string available, string resolution, string notes) =>
        $"{renderer,-14} {available,-11} {resolution,-16} {notes}";

    private void SetBackgroundRendering (bool enabled)
    {
        _cellImageView.UseBackgroundRendering = enabled;
        _rasterImageView.UseBackgroundRendering = enabled;
    }

    private void SetUseRasterGraphics (bool enabled)
    {
        _rasterImageView.UseRasterGraphics = enabled;
        _rasterImageView.SetNeedsDraw ();

        UpdateRasterCapabilityMatrix (enabled);
    }

    private static string SizeText (Size size) => $"{size.Width}x{size.Height} px/cell";

    private void UpdateRasterCapabilityMatrix (bool? rasterEnabledOverride = null)
    {
        bool rasterEnabled = rasterEnabledOverride ?? _cbUseRasterGraphics.Value != CheckState.UnChecked;
        bool kittyActive = IsImageViewKittyActive (rasterEnabled);
        bool sixelActive = IsImageViewSixelActive (rasterEnabled);
        bool cellActive = !rasterEnabled || (!kittyActive && !sixelActive);
        string driverName = _app.Driver?.GetName () ?? "unknown";
        bool trueColor = _app.Driver?.SupportsTrueColor == true && !Driver.Force16Colors;
        bool legacy = _app.Driver?.IsLegacyConsole == true;

        _driverStatus.Text = $"Driver: {driverName}; true color: {YesNo (trueColor)}; legacy console: {YesNo (legacy)}";
        _cellStatus.Text = Row ("Cell colors", "yes", "1 cell", cellActive ? "active" : "fallback");

        bool? kittySupported = _kittyGraphicsSupportResult is null ? null : _kittyGraphicsSupportResult.IsSupported;
        string kittyResolution = _kittyGraphicsSupportResult is { } kitty ? SizeText (kitty.Resolution) : "-";
        _kittyStatus.Text = Row ("Kitty", ProtocolState (kittySupported), kittyResolution, kittyActive ? "active" : "auto-preferred");

        bool? sixelSupported = _sixelSupportResult is null ? null : _sixelSupportResult.IsSupported;
        string sixelResolution = _sixelSupportResult is { } sixel ? SizeText (sixel.Resolution) : "-";

        string sixelNotes = _sixelSupportResult is { IsSupported: true } supportedSixel
                                ? $"{supportedSixel.MaxPaletteColors} colors; alpha {YesNo (supportedSixel.SupportsTransparency)}"
                                : "fallback after Kitty";
        _sixelStatus.Text = Row ("Sixel", ProtocolState (sixelSupported), sixelResolution, sixelActive ? $"active; {sixelNotes}" : sixelNotes);

        UpdateRasterProtocolSelector ();
        _selectedStatus.Text = $"Selected raster path: {GetSelectedRendererName (rasterEnabled, kittyActive, sixelActive)}";
        _win.SetNeedsDraw ();
    }

    private void UpdateRasterImage (Color [,] image)
    {
        SixelEncoder encoder = new ();

        if (_sixelSupportResult is { } sixel)
        {
            encoder.Quantizer.MaxColors = Math.Min (encoder.Quantizer.MaxColors, sixel.MaxPaletteColors);
        }

        encoder.Quantizer.PaletteBuildingAlgorithm = GetPaletteBuilder ();
        encoder.Quantizer.DistanceAlgorithm = GetDistanceAlgorithm ();
        _rasterImageView.SixelEncoder = encoder;
        _rasterImageView.Image = image;
    }

    private void UpdateRasterSupportState (SixelSupportResult? sixelResult, KittyGraphicsSupportResult? kittyResult)
    {
        _sixelSupportResult = sixelResult;
        _kittyGraphicsSupportResult = kittyResult;
        ApplyRasterProtocolSelection ();

        _pxX.Value = GetDefaultFirePixelsPerColumn ();
        _pxY.Value = GetDefaultFirePixelsPerRow ();

        if (_rasterImageView.Image is { } image)
        {
            UpdateRasterImage (image);
        }

        UpdateRasterCapabilityMatrix ();
    }

    private void UpdateRasterProtocolSelector ()
    {
        bool bothSupported = _kittyGraphicsSupportResult is { IsSupported: true } && _sixelSupportResult is { IsSupported: true };
        _osRasterProtocol.Enabled = bothSupported;

        if (!bothSupported && _osRasterProtocol.Value != RASTER_PROTOCOL_AUTO)
        {
            _osRasterProtocol.Value = RASTER_PROTOCOL_AUTO;
        }
    }

    private string GetSelectedRendererName (bool rasterEnabled, bool kittyActive, bool sixelActive)
    {
        if (!rasterEnabled)
        {
            return "Cell renderer";
        }

        if (kittyActive)
        {
            return "Kitty graphics";
        }

        if (sixelActive)
        {
            return "Sixel";
        }

        return "Cell renderer fallback";
    }

    private bool ShouldUseKittyGraphics ()
    {
        if (_kittyGraphicsSupportResult is not { IsSupported: true })
        {
            return false;
        }

        if (_osRasterProtocol.Value == RASTER_PROTOCOL_SIXEL && _sixelSupportResult is { IsSupported: true })
        {
            return false;
        }

        return true;
    }

    private static string YesNo (bool value) => value ? "yes" : "no";

    private void Win_SubViewsLaidOut (object? sender, LayoutEventArgs e)
    {
        Size currentSize = _win.Viewport.Size;

        if (_winSize == currentSize)
        {
            return;
        }

        _winSize = currentSize;

        if (_fire is not null)
        {
            GenerateRasterFire (false);
        }
    }

    private sealed class ImagesWindow (Images scenario) : Window
    {
        protected override void OnDrawComplete (DrawContext? context)
        {
            base.OnDrawComplete (context);
            scenario.DrawFire ();
        }

        internal override void CollectActiveRasterImageIds (HashSet<string> ids)
        {
            if (!Visible)
            {
                return;
            }

            base.CollectActiveRasterImageIds (ids);

            if (scenario is { _withoutImageView: true, _fire: { } })
            {
                ids.Add (FIRE_RASTER_IMAGE_ID);
            }
        }
    }
}
