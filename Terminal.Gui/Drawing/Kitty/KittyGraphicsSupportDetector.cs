namespace Terminal.Gui.Drawing;

/// <summary>
///     Detects whether the active terminal supports the Kitty graphics protocol using a direct RGB query.
/// </summary>
/// <remarks>
///     <para>
///         If the query is unavailable or times out without a reply, detection checks:
///         <list type="number">
///             <item><c>KITTY_WINDOW_ID</c> — set by the Kitty terminal emulator.</item>
///             <item><c>TERM_PROGRAM</c> equal to <c>kitty</c>, <c>ghostty</c>, or <c>rio</c>.</item>
///             <item><c>TERM_PROGRAM</c> equal to <c>iTerm.app</c> with <c>TERM_PROGRAM_VERSION</c> 3.5.6 or later.</item>
///         </list>
///     </para>
///     <para>
///         When support is confirmed, the detector attempts to derive the pixel-per-cell
///         <see cref="KittyGraphicsSupportResult.Resolution"/> via an ANSI cell-size query,
///         falling back to window-size queries.
///     </para>
/// </remarks>
public class KittyGraphicsSupportDetector
{
    private readonly IDriver? _driver;

    /// <summary>
    ///     Creates a new instance of the <see cref="KittyGraphicsSupportDetector"/> class.
    /// </summary>
    public KittyGraphicsSupportDetector () { }

    /// <summary>
    ///     Creates a new instance of the <see cref="KittyGraphicsSupportDetector"/> class
    ///     bound to the specified driver (used for resolution queries).
    /// </summary>
    /// <param name="driver">The driver to send ANSI requests through.</param>
    public KittyGraphicsSupportDetector (IDriver driver)
    {
        ArgumentNullException.ThrowIfNull (driver);
        _driver = driver;
    }

    /// <summary>
    ///     Detects Kitty graphics protocol support and invokes <paramref name="resultCallback"/>
    ///     with the result.  When support is detected the detector also attempts to resolve
    ///     <see cref="KittyGraphicsSupportResult.Resolution"/> via ANSI queries; if those are
    ///     unavailable the default 10×20 resolution is used.
    /// </summary>
    /// <param name="resultCallback">Called when detection is complete.</param>
    public void Detect (Action<KittyGraphicsSupportResult> resultCallback)
    {
        ArgumentNullException.ThrowIfNull (resultCallback);

        if (_driver?.GetInputProcessor ()?.GetParser () is not AnsiResponseParserBase parser || _driver.IsLegacyConsole)
        {
            ResolveSupport (IsKittySupportedByEnvironment (), resultCallback);

            return;
        }

        int imageId = Random.Shared.Next (1, int.MaxValue);
        string idParameter = $"i={imageId}";
        bool completed = false;

        parser.KittyGraphicsReply += OnGraphicsReply;

        try
        {
            // Send DA1 in the same write. Its reply ends the query on terminals that ignore APC.
            _driver.QueueAnsiRequest (new AnsiEscapeSequenceRequest
            {
                Request = $"\x1b_Ga=q,{idParameter},t=d,f=24,s=1,v=1;AAAA{EscSeqUtils.ST}{EscSeqUtils.CSI_SendDeviceAttributes.Request}",
                Terminator = "c",
                Value = "?",
                ResponseReceived = _ => Complete (false),
                Abandoned = () => Complete (IsKittySupportedByEnvironment ())
            });
        }
        catch (Exception ex) when (!completed && ex is IOException or NotSupportedException)
        {
            completed = true;
            parser.KittyGraphicsReply -= OnGraphicsReply;
            resultCallback (new KittyGraphicsSupportResult { IsSupported = IsKittySupportedByEnvironment () });
        }
        catch
        {
            parser.KittyGraphicsReply -= OnGraphicsReply;

            throw;
        }

        return;

        void OnGraphicsReply (string reply)
        {
            int separator = reply.IndexOf (';');

            if (separator < 0 || !reply [3..separator].Split (',').Contains (idParameter))
            {
                return;
            }

            Complete (reply [(separator + 1)..^2] == "OK");
        }

        void Complete (bool supported)
        {
            if (completed)
            {
                return;
            }

            completed = true;
            parser.KittyGraphicsReply -= OnGraphicsReply;
            ResolveSupport (supported, resultCallback);
        }
    }

    private void ResolveSupport (bool supported, Action<KittyGraphicsSupportResult> resultCallback)
    {
        KittyGraphicsSupportResult result = new () { IsSupported = supported };

        if (!result.IsSupported || _driver is null || _driver.IsLegacyConsole)
        {
            resultCallback (result);

            return;
        }

        QueueRequest (EscSeqUtils.CSI_RequestSixelResolution,
                      response =>
                      {
                          System.Text.RegularExpressions.Match match =
                              System.Text.RegularExpressions.Regex.Match (response, @"\[6;(\d+);(\d+)t$");

                          if (!match.Success
                              || !int.TryParse (match.Groups [1].Value, out int height)
                              || !int.TryParse (match.Groups [2].Value, out int width)
                              || width <= 0
                              || height <= 0)
                          {
                              TryComputeResolution (result, resultCallback);

                              return;
                          }

                          result.Resolution = new Size (width, height);
                          resultCallback (result);
                      },
                      () => TryComputeResolution (result, resultCallback));
    }

    private static bool IsKittySupportedByEnvironment ()
    {
        string? kittyWindowId = Environment.GetEnvironmentVariable ("KITTY_WINDOW_ID");

        if (!string.IsNullOrWhiteSpace (kittyWindowId))
        {
            return true;
        }

        string? termProgram = Environment.GetEnvironmentVariable ("TERM_PROGRAM");

        if (string.Equals (termProgram, "iTerm.app", StringComparison.OrdinalIgnoreCase))
        {
            return Version.TryParse (Environment.GetEnvironmentVariable ("TERM_PROGRAM_VERSION"), out Version? version)
                   && version >= new Version (3, 5, 6);
        }

        return string.Equals (termProgram, "kitty", StringComparison.OrdinalIgnoreCase)
               || string.Equals (termProgram, "ghostty", StringComparison.OrdinalIgnoreCase)
               || string.Equals (termProgram, "rio", StringComparison.OrdinalIgnoreCase);
    }

    private void TryComputeResolution (KittyGraphicsSupportResult result, Action<KittyGraphicsSupportResult> resultCallback)
    {
        string? consoleSize;

        QueueRequest (EscSeqUtils.CSI_RequestWindowSizeInPixels,
                      r1 =>
                      {
                          consoleSize = r1;

                          QueueRequest (EscSeqUtils.CSI_ReportWindowSizeInChars,
                                        r2 =>
                                        {
                                            if (consoleSize is { })
                                            {
                                                ComputeResolution (result, consoleSize, r2);
                                            }

                                            resultCallback (result);
                                        },
                                        () => resultCallback (result));
                      },
                      () => resultCallback (result));
    }

    private static void ComputeResolution (KittyGraphicsSupportResult result, string consoleSize, string sizeInChars)
    {
        System.Text.RegularExpressions.Match pixelMatch =
            System.Text.RegularExpressions.Regex.Match (consoleSize, @"\[\d+;(\d+);(\d+)t$");

        System.Text.RegularExpressions.Match charMatch =
            System.Text.RegularExpressions.Regex.Match (sizeInChars, @"\[\d+;(\d+);(\d+)t$");

        if (!pixelMatch.Success
            || !charMatch.Success
            || !int.TryParse (pixelMatch.Groups [1].Value, out int pixelHeight)
            || !int.TryParse (pixelMatch.Groups [2].Value, out int pixelWidth)
            || !int.TryParse (charMatch.Groups [1].Value, out int charHeight)
            || !int.TryParse (charMatch.Groups [2].Value, out int charWidth)
            || charWidth == 0
            || charHeight == 0)
        {
            return;
        }

        result.Resolution = new Size (
            (int)Math.Round ((double)pixelWidth / charWidth),
            (int)Math.Round ((double)pixelHeight / charHeight));
    }

    private void QueueRequest (AnsiEscapeSequence req, Action<string> responseCallback, Action abandoned)
    {
        AnsiEscapeSequenceRequest newRequest = new ()
        {
            Request = req.Request,
            Value = req.Value,
            Terminator = req.Terminator,
            ResponseReceived = responseCallback!,
            Abandoned = abandoned
        };

        _driver?.QueueAnsiRequest (newRequest);
    }
}
