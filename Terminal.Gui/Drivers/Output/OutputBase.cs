using System.Collections.Concurrent;

namespace Terminal.Gui.Drivers;

/// <summary>
///     Abstract base class to assist with implementing <see cref="IOutput"/>.
/// </summary>
public abstract class OutputBase
{
    /// <summary>
    ///     Whether the last <c>SetCursor</c> call reached the terminal. Subclasses reset it when a call starts and set it
    ///     only after the cursor write succeeded; <c>SetCursor</c> can return without writing (inline placement unknown,
    ///     resize pending) or swallow an I/O error.
    /// </summary>
    internal bool CursorApplied { get; set; } = true;

    // The flags pushed by the driver, independent of the asynchronous capability report.
    internal KittyKeyboardFlags PushedKittyKeyboardFlags { get; set; }

    // Retry an interrupted push on the next resume, after re-entering the app's screen.
    internal KittyKeyboardFlags PendingKittyKeyboardFlags { get; set; }

    /// <summary>
    ///     Initializes a new instance of the <see cref="OutputBase"/> class and detects whether the output is attached to a real terminal device.
    /// </summary>
    protected OutputBase ()
    {
        IsAttachedToTerminal = Driver.IsAttachedToTerminal (out _, out _);
        CaptureOutput = !IsAttachedToTerminal;
        // Bind the virtual methods once: old subclasses can flush before a physical color change
        // or provide their entire sink through StringBuilder. Preserve both contracts without
        // converting every built-in frame back to text or using reflection on each cell.
        Action<StringBuilder, Attribute, TextStyle> attributeWriter = AppendOrWriteAttribute;
        _usesLegacyAttributeWriter = attributeWriter.Method.DeclaringType != typeof (OutputBase);
        Action<StringBuilder> stringWriter = Write;
        _stringWriterType = stringWriter.Method.DeclaringType;
    }

    private readonly bool _usesLegacyAttributeWriter;
    private StringBuilder? _legacyAttributeText;
    private readonly Type? _stringWriterType;

    /// <summary>Gets whether a derived StringBuilder sink needs forwarding outside the current compatibility call.</summary>
    private protected bool HasCustomStringWriter (Type builtInType) => !_forwardingLegacyWrite && _stringWriterType != builtInType;

    /// <summary>Gets whether a derived output uses the original StringBuilder attribute hook.</summary>
    private protected bool UsesLegacyAttributeWriter => _usesLegacyAttributeWriter;

    /// <summary>
    ///     Gets whether this output instance is attached to a real terminal device.
    /// </summary>
    protected bool IsAttachedToTerminal { get; }

    /// <inheritdoc cref="IOutput.Force16Colors"/>
    public bool Force16Colors
    {
        get;
        set
        {
            if (IsLegacyConsole && !value)
            {
                return;
            }

            field = value;
        }
    }

    /// <inheritdoc cref="IOutput.IsLegacyConsole"/>
    public bool IsLegacyConsole
    {
        get;
        set
        {
            field = value;

            if (value) // If legacy console (true), force 16 colors
            {
                Force16Colors = true;
            }
        }
    }

    /// <inheritdoc cref="IOutput.UseKittyGraphics"/>
    public bool UseKittyGraphics { get; set; }

    private readonly ConcurrentQueue<SixelToRender> _sixels = [];

    /// <inheritdoc cref="IOutput.GetSixels"/>
    public ConcurrentQueue<SixelToRender> GetSixels () => _sixels;

    // Last text style used, for updating style with EscSeqUtils.CSI_AppendTextStyleChange().
    private TextStyle _redrawTextStyle = TextStyle.None;

    // Last URL used for tracking hyperlink state
    private string? _lastUrl = null;

    // Rows that contained URLs in the last rendered frame; used to emit OSC 8 close
    // before re-rendering a row that has since lost all URL cells, so terminals don't
    // keep stale hyperlink metadata.
    private readonly HashSet<int> _rowsWithUrls = [];

    // Identifies the buffer state we last synced _rowsWithUrls against. When the buffer
    // is replaced, resized, or its URL maps are wiped, this stops matching and we drop
    // the stale tracking before reading it.
    private IOutputBuffer? _lastTrackedBuffer;
    private int _lastTrackedRows;
    private int _lastTrackedCols;
    private int _lastTrackedUrlVersion;

    private readonly StringBuilder _lastOutputStringBuilder = new ();
    private bool _clearLastOutputPending;
    private readonly Utf8Buffer _rowBuffer = new ();
    private bool _forwardingLegacyWrite;

    /// <summary>
    ///     Enables capture for <see cref="GetLastOutput"/>. Headless outputs capture by default
    ///     for tests; terminal-attached outputs must opt in to avoid decoding every write.
    ///     To configure capture, use the concrete <see cref="OutputBase"/> implementation;
    ///     <see cref="IOutput"/> does not require this optional diagnostic feature.
    ///     Disabling capture clears previously captured text and releases its storage.
    /// </summary>
    public bool CaptureOutput
    {
        get;
        set
        {
            field = value;

            if (value)
            {
                return;
            }

            _lastOutputStringBuilder.Clear ();
            _lastOutputStringBuilder.Capacity = 0;
            _clearLastOutputPending = false;
        }
    }

    // Kitty image ids placed on the previous Write, keyed by RasterImageCommand.Id. A single image
    // can occupy more than one placement when its visible region is fragmented by clipping (e.g. a
    // SubView punches a hole), and each fragment needs its own image id — sharing one id makes each
    // a=T overwrite the previous fragment's data. Kitty placements persist until explicitly deleted
    // (unlike Sixel, which is erased by redrawing cells), so every id placed last frame must be
    // deleted when the image is resized, re-fragmented, or removed.
    private readonly Dictionary<string, List<int>> _placedKittyImageIds = [];

    // The visible destination fragments each Kitty image occupied on the previous Write, keyed by
    // RasterImageCommand.Id. When the geometry is unchanged a repaint can replace the placements in
    // place (no delete, no flash); only a changed layout needs the prior placements deleted first.
    private readonly Dictionary<string, List<Rectangle>> _placedKittyGeometry = [];

    // Source-crop mode (RasterImageCommand.SourceRect set): the full image is transmitted once and kept
    // resident; pan/zoom then only moves the crop via placement updates. Maps RasterImageCommand.Id to the
    // full-image pixel array currently resident in the terminal (re-transmitted only when it changes), and to
    // the placement ids displayed last frame (so a shrunk fragment set can delete its now-unused placements).
    private readonly Dictionary<string, Color [,]> _kittyTransmittedImage = [];

    // The RasterImageCommand.SourceVersion last transmitted per id. A reused buffer (same array instance,
    // new contents) keeps the same reference but bumps the version, so this catches updates the reference
    // comparison would miss.
    private readonly Dictionary<string, int> _kittyTransmittedVersion = [];
    private readonly Dictionary<string, List<int>> _kittyPlacementIds = [];

    // The image id currently resident+displayed for a source-crop command. New pixels are double-buffered:
    // transmitted to the OTHER id and placed on top before the old id is deleted, so a sharpen-on-zoom
    // re-raster never blanks the placement.
    private readonly Dictionary<string, int> _kittyCurrentImageId = [];

    /// <summary>
    ///     Writes dirty cells from the buffer to the console. Iterates rows/cols, skips clean cells,
    ///     batches dirty cells into ANSI sequences, emits OSC 8 hyperlink start/close around URL cells,
    ///     and finally renders queued sixel images. Cursor visibility is managed by
    ///     <c>ApplicationMainLoop.SetCursor()</c>.
    /// </summary>
    /// <remarks>
    ///     To update output from background work, dispatch the update to the application's main loop.
    ///     Writes and mutations of the buffer must be serialized on that thread. A failed built-in frame
    ///     write restores consumed dirty flags and invalidates raster state so the buffer can be retried.
    /// </remarks>
    public virtual void Write (IOutputBuffer buffer)
    {
        Rectangle [] clearedInlineSixels = GetClearedInlineSixels (buffer);
        OutputDirtyState dirtyState = new (buffer, ref _dirtyChanges);
        _clearLastOutputPending = true;
        _kittyImagesTouchedThisFrame.Clear ();
        bool synchronizeSixelOverlay = this is AnsiOutput { AppModel: AppModel.FullScreen }
                                      && !IsLegacyConsole
                                      && !UseKittyGraphics
                                      && buffer.GetRasterImages ().Any (image => image.RenderAfterText && (image.IsDirty || image.AlwaysRender));

        try
        {
            if (_recoverOutputState && !IsLegacyConsole)
            {
                // A short native write can leave a control string open and terminal state uncertain.
                WriteEncodedString ("\u001b\\" + EscSeqUtils.OSC_EndHyperlink () + EscSeqUtils.CSI_ResetAttributes);

                if (_recoverSynchronizedOutput)
                {
                    WriteEncodedString (EscSeqUtils.CSI + "?2026l");
                }

                _redrawTextStyle = TextStyle.None;
            }

            if (synchronizeSixelOverlay)
            {
                _recoverSynchronizedOutput = true;
                WriteEncodedString (EscSeqUtils.CSI + "?2026h");
            }

            if (!IsLegacyConsole)
            {
                if (!UseKittyGraphics)
                {
                    // Kitty placements survive text and Sixel writes, even when the same command IDs are reused.
                    QueueResidentKittyDeletes ();
                }

                foreach (int imageId in _kittyDeletesToRetry)
                {
                    DeleteKittyImage (imageId);
                }
            }

            WriteFrame (buffer, ref dirtyState);

            if (synchronizeSixelOverlay)
            {
                WriteEncodedString (EscSeqUtils.CSI + "?2026l");
            }

            FlushFrame ();
            _inlineSixelPlacements.ExceptWith (clearedInlineSixels);
            _recoverOutputState = false;
            _recoverSynchronizedOutput = false;
            _kittyDeletesToRetry.Clear ();
        }
        catch
        {
            dirtyState.Restore ();
            InvalidatePhysicalState (buffer);
            throw;
        }
    }

    // Batched outputs must flush inside the dirty-state transaction.
    internal virtual void FlushFrame () { }

    private bool _recoverOutputState;
    private bool _recoverSynchronizedOutput;
    internal bool HasPendingOutputRecovery => _recoverOutputState;
    private int []? _dirtyChanges;
    private readonly HashSet<int> _kittyImagesTouchedThisFrame = [];
    private readonly HashSet<int> _kittyDeletesToRetry = [];

    internal void ResetInlineTextState ()
    {
        _redrawTextStyle = TextStyle.None;
        _lastUrl = null;
    }

    // Retain emitted Sixel areas until a successful dense text repaint has erased them.
    // Legacy queued Sixels have no cell dimensions, so their placement cannot be proven cleared.
    private readonly HashSet<Rectangle> _inlineSixelPlacements = [];
    private bool _inlineUntrackedSixel;

    private void TrackInlineSixelPlacement (Rectangle rectangle)
    {
        if (_inlineUntrackedSixel)
        {
            return;
        }
        // Bound tracking even for a long-lived image animation that never requests printing.
        if (_inlineSixelPlacements.Count >= 1024)
        {
            _inlineUntrackedSixel = true;
            _inlineSixelPlacements.Clear ();
            return;
        }
        int origin = (this as AnsiOutput)?.AppScreenGetter?.Invoke ().Y ?? 0;
        _inlineSixelPlacements.Add (rectangle with { Y = rectangle.Y + origin });
    }

    private Rectangle [] GetClearedInlineSixels (IOutputBuffer buffer)
    {
        if (_inlineSixelPlacements.Count == 0 || !_sixels.IsEmpty)
        {
            return [];
        }
        IReadOnlyList<Rectangle> rasterRectangles = GetRasterCellRectangles (buffer);
        int origin = (this as AnsiOutput)?.AppScreenGetter?.Invoke ().Y ?? 0;
        return _inlineSixelPlacements.Where (IsRepainted).ToArray ();

        bool IsRepainted (Rectangle physicalRectangle)
        {
            Rectangle rectangle = physicalRectangle with { Y = physicalRectangle.Y - origin };
            if (rasterRectangles.Any (active => active.IntersectsWith (rectangle)))
            {
                return false;
            }
            if (rectangle.X < 0 || rectangle.Y < 0 || rectangle.Right > buffer.Cols || rectangle.Bottom > buffer.Rows || buffer.Contents is null)
            {
                return false;
            }
            for (int row = rectangle.Y; row < rectangle.Bottom; row++)
                for (int column = rectangle.X; column < rectangle.Right; column++)
                {
                    if (!buffer.Contents [row, column].IsDirty)
                    {
                        return false;
                    }
                }
            return true;
        }
    }

    internal bool HasInlineRasterState (IOutputBuffer buffer) =>
        buffer.GetRasterImages ().Count > 0 || !_sixels.IsEmpty || _placedKittyImageIds.Count > 0
        || _kittyCurrentImageId.Count > 0 || _kittyDeletesToRetry.Count > 0 || _inlineUntrackedSixel || _inlineSixelPlacements.Count > 0;

    // Raw driver writes can also fail midway through an OSC/DCS control string.
    internal void InvalidatePhysicalState (IOutputBuffer buffer)
    {
        RecoverRasterState (buffer);
        _recoverOutputState = true;
    }

    private void RecoverRasterState (IOutputBuffer buffer)
    {
        _kittyDeletesToRetry.UnionWith (_kittyImagesTouchedThisFrame);
        QueueResidentKittyDeletes ();

        foreach (RasterImageCommand command in buffer.GetRasterImages ())
        {
            command.IsDirty = true;
            command.NeedsTransparentCellClear = true;
        }

        foreach (SixelToRender sixel in GetSixels ())
        {
            sixel.IsDirty = true;
        }
    }

    // Shutdown has no next frame to flush deletes for removed or still-visible images.
    private protected int [] TakeKittyImageIdsForCleanup ()
    {
        QueueResidentKittyDeletes ();
        int [] imageIds = [.. _kittyDeletesToRetry];
        _kittyDeletesToRetry.Clear ();

        return imageIds;
    }

    private void QueueResidentKittyDeletes ()
    {
        foreach (List<int> imageIds in _placedKittyImageIds.Values)
        {
            _kittyDeletesToRetry.UnionWith (imageIds);
        }

        _kittyDeletesToRetry.UnionWith (_kittyCurrentImageId.Values);
        _placedKittyImageIds.Clear ();
        _placedKittyGeometry.Clear ();
        _kittyTransmittedImage.Clear ();
        _kittyTransmittedVersion.Clear ();
        _kittyPlacementIds.Clear ();
        _kittyCurrentImageId.Clear ();
    }

    private void WriteFrame (IOutputBuffer buffer, ref OutputDirtyState dirtyState)
    {
        using Utf8BufferLease lease = new (_rowBuffer);
        Utf8Buffer outputBuffer = lease.Buffer;
        var top = 0;
        var left = 0;
        int rows = buffer.Rows;
        int cols = buffer.Cols;
        Attribute? redrawAttr = null;
        int lastCol = -1;

        InvalidateRowsWithUrlsIfStale (buffer, rows, cols);
        IReadOnlyList<Rectangle> rasterCellRectangles = GetRasterCellRectangles (buffer, excludeSixelOverlays: !UseKittyGraphics);

        // Erase Kitty placements for images that were present last frame but are gone now. Kitty
        // placements persist until explicitly deleted, so removed images would otherwise linger.
        if (!IsLegacyConsole && UseKittyGraphics)
        {
            EmitVanishedKittyDeletes (buffer);
        }

        // Ordinary images precede text. Composites and overlays follow it.
        IReadOnlyList<RasterImageCommand> images = buffer.GetRasterImages ();
        IReadOnlyList<RasterImageCommand> frame = UseKittyGraphics || IsLegacyConsole ? images : SixelCompositor.Compose (images, buffer.Contents);

        if (!IsLegacyConsole)
        {
            ClearRasterBlankCells (buffer, ref dirtyState);
            RenderRasterImages (buffer, images, frame, renderAfterText: false);
        }

        // Process each row
        for (int row = top; row < rows; row++)
        {
            // Skip rows that have no dirty cells — avoids emitting cursor-move sequences
            // for rows that were never drawn (important for inline mode where only the
            // view's rows are dirty and the rest of the buffer is clean).
            if (!buffer.DirtyLines [row])
            {
                continue;
            }

            if (!SetCursorPositionImpl (0, row))
            {
                return;
            }

            if (!IsLegacyConsole && buffer is OutputBufferImpl outputBuffer2)
            {
                outputBuffer2.SyncAutoUrlsForRow (row);
            }

            bool rowHadUrlsPreviously = _rowsWithUrls.Contains (row);
            bool rowHasUrlsNow = !IsLegacyConsole && RowContainsUrls (buffer, row, cols);

            outputBuffer.Clear ();
            _lastUrl = null; // Reset URL state at the start of each row

            if (!IsLegacyConsole && rowHadUrlsPreviously && !rowHasUrlsNow)
            {
                outputBuffer.AppendAscii (EscSeqUtils.OSC_EndHyperlink ());
            }

            lastCol = 0;
            var outputWidth = 0;

            // Process columns in row
            for (int col = left; col < cols; col++)
            {
                // Skip clean cells, plus blank cells owned by raster images. Raster-owned
                // blanks must not be emitted because normal text output would erase Sixel
                // images and is unnecessary over Kitty's transparent-cleared placement.
                bool skipRasterBlank = IsRasterCoveredBlankCell (buffer, row, col, rasterCellRectangles);

                if (!buffer.Contents! [row, col].IsDirty || skipRasterBlank)
                {
                    if (skipRasterBlank)
                    {
                        dirtyState.ClearCell (row, col);
                    }

                    if (outputWidth > 0)
                    {
                        // This clears outputBuffer
                        WriteToConsole (outputBuffer, ref lastCol, ref outputWidth);
                    }

                    continue;
                }

                // Position the cursor once at the beginning of each dirty run. Clean gaps
                // are skipped without emitting one cursor-position sequence per cell.
                if (outputWidth == 0 && col != lastCol)
                {
                    if (!SetCursorPositionImpl (col, row))
                    {
                        return;
                    }

                    lastCol = col;
                }

                // Handle URL hyperlink state changes
                if (!IsLegacyConsole)
                {
                    string? cellUrl = buffer.GetCellUrl (col, row);

                    if (cellUrl != _lastUrl)
                    {
                        // If we were in a hyperlink, end it
                        if (_lastUrl is { })
                        {
                            outputBuffer.Append (EscSeqUtils.OSC_EndHyperlink ());
                        }

                        // If starting a new hyperlink, begin it
                        if (!string.IsNullOrEmpty (cellUrl))
                        {
                            outputBuffer.Append (EscSeqUtils.OSC_StartHyperlink (cellUrl));
                        }

                        _lastUrl = cellUrl;
                    }
                }

                // Append dirty cell as ANSI and mark clean
                int cellCol = col;
                Cell cell = buffer.Contents [row, col];
                dirtyState.ClearCell (row, col);
                AppendCellAnsi (cell, outputBuffer, ref redrawAttr, ref _redrawTextStyle, cols, ref col, ref outputWidth);

                if (col != cellCol)
                {
                    // Was a wide grapheme so mark clean next cell
                    // See https://github.com/tui-cs/Terminal.Gui/issues/4466
                    dirtyState.ClearCell (row, col);
                }
            }

            // Track row's URL status BEFORE the early-exit so _rowsWithUrls stays consistent
            // with the buffer state — even for rows whose cells were all flushed via WriteToConsole
            // during the row scan (leaving outputBuffer empty at this point).
            if (!IsLegacyConsole)
            {
                if (rowHasUrlsNow)
                {
                    _rowsWithUrls.Add (row);
                }
                else
                {
                    _rowsWithUrls.Remove (row);
                }
            }

            // Every dirty cell in this row has now been consumed. Drawing operations will
            // set this flag again when they modify the row in a later frame.
            dirtyState.ClearLine (row);

            // Flush buffered output for row. Even when nothing remains buffered, an OSC 8 hyperlink
            // may still be open in the terminal because it was started in a prior batch flushed by
            // WriteToConsole and the row ended (or only clean cells followed) before any cell with
            // a different URL closed it. Emit the close so the link does not bleed into later rows.
            if (outputBuffer.Length <= 0 && _lastUrl is null)
            {
                continue;
            }

            if (IsLegacyConsole)
            {
                if (outputBuffer.Length > 0)
                {
                    Write (outputBuffer.AsSpan ());
                }

                continue;
            }

            if (_lastUrl is { })
            {
                outputBuffer.AppendAscii (EscSeqUtils.OSC_EndHyperlink ());
                _lastUrl = null;
            }

            Write (outputBuffer.AsSpan ());
        }

        if (IsLegacyConsole)
        {
            return;
        }

        if (!UseKittyGraphics && images.Count > 0)
        {
            foreach (Point point in GetCoveredGlyphs (buffer, images, snapshot: false))
            {
                if (SetCursorPositionImpl (point.X, point.Y))
                {
                    WriteTransparentBlankCell ();
                }
            }
        }

        RenderRasterImages (buffer, images, frame, renderAfterText: true);

        // Render queued sixel images
        foreach (SixelToRender s in GetSixels ())
        {
            if (string.IsNullOrWhiteSpace (s.SixelData) || (!s.IsDirty && !s.AlwaysRender))
            {
                continue;
            }

            SetCursorPositionImpl (s.ScreenPosition.X, s.ScreenPosition.Y);
            if (this is AnsiOutput { AppModel: AppModel.Inline })
            {
                _inlineUntrackedSixel = true;
            }
            WriteEncodedString (s.SixelData);
            s.IsDirty = false;
        }
    }

    // Writes are serialized by the main loop; a finally scope also releases oversized row buffers.
    private readonly struct Utf8BufferLease (Utf8Buffer buffer) : IDisposable
    {
        public Utf8Buffer Buffer { get; } = buffer;

        public void Dispose ()
        {
            Buffer.Clear ();
            Buffer.TrimExcess ();
        }
    }

    /// <inheritdoc cref="IOutput.GetLastOutput"/>
    public virtual string GetLastOutput () => _lastOutputStringBuilder.ToString ();

    /// <summary>
    ///     Changes the color and text style of the console to the given <paramref name="attr"/> and
    ///     <paramref name="redrawTextStyle"/>.
    ///     If command can be buffered in line with other output (e.g. CSI sequence) then it should be appended to
    ///     <paramref name="output"/>
    ///     otherwise the relevant output state should be flushed directly (e.g. by calling relevant win 32 API method).
    ///     <para>
    ///         When a color is <see cref="Color.None"/> (alpha = 0), the terminal's default foreground or
    ///         background color is used via ANSI reset sequences (CSI 39m / CSI 49m), allowing native terminal
    ///         transparency to show through.
    ///     </para>
    ///     <para>
    ///         When writing a frame, text buffered before the attribute change has already been written, so
    ///         <paramref name="output"/> is empty on entry.
    ///     </para>
    /// </summary>
    /// <param name="output"></param>
    /// <param name="attr"></param>
    /// <param name="redrawTextStyle"></param>
    protected virtual void AppendOrWriteAttribute (StringBuilder output, Attribute attr, TextStyle redrawTextStyle)
    {
        if (attr.Foreground == Color.None)
        {
            EscSeqUtils.CSI_AppendResetForegroundColor (output);
        }
        else if (Force16Colors)
        {
            output.Append (EscSeqUtils.CSI_SetForegroundColor (attr.Foreground.GetAnsiColorCode ()));
        }
        else
        {
            EscSeqUtils.CSI_AppendForegroundColorRGB (output, attr.Foreground.R, attr.Foreground.G, attr.Foreground.B);
        }

        if (attr.Background == Color.None)
        {
            EscSeqUtils.CSI_AppendResetBackgroundColor (output);
        }
        else if (Force16Colors)
        {
            output.Append (EscSeqUtils.CSI_SetBackgroundColor (attr.Background.GetAnsiColorCode ()));
        }
        else
        {
            EscSeqUtils.CSI_AppendBackgroundColorRGB (output, attr.Background.R, attr.Background.G, attr.Background.B);
        }

        EscSeqUtils.CSI_AppendTextStyleChange (output, redrawTextStyle, attr.Style);
    }

    // Keep the pre-#5650 protected StringBuilder hook for downstream subclasses. Only
    // subclasses that override it take the conversion path; built-in renderers use UTF-8.
    internal virtual void AppendOrWriteAttributeUtf8 (Utf8Buffer output, Attribute attr, TextStyle redrawTextStyle)
    {
        if (_usesLegacyAttributeWriter)
        {
            // Flush pending text first (as the built-in Win32 hook does) so an out-of-band color
            // change stays ordered without re-decoding the whole pending row on every attribute.
            if (output.Length > 0)
            {
                Write (output.AsSpan ());
                output.Clear ();
            }

            StringBuilder attributeText = _legacyAttributeText ??= new ();
            attributeText.Clear ();
            AppendOrWriteAttribute (attributeText, attr, redrawTextStyle);

            // Encode once: StringBuilder chunks can split a UTF-16 surrogate pair.
            if (attributeText.Length > 0)
            {
                output.Append (attributeText.ToString ());
            }

            return;
        }

        if (attr.Foreground == Color.None)
        {
            output.AppendAscii (EscSeqUtils.CSI);
            output.AppendAscii ("39m");
        }
        else if (Force16Colors)
        {
            output.AppendAscii (EscSeqUtils.CSI_SetForegroundColor (attr.Foreground.GetAnsiColorCode ()));
        }
        else
        {
            output.AppendAscii (EscSeqUtils.CSI);
            output.AppendAscii ("38;2;");
            output.AppendInt (attr.Foreground.R);
            output.AppendByte ((byte)';');
            output.AppendInt (attr.Foreground.G);
            output.AppendByte ((byte)';');
            output.AppendInt (attr.Foreground.B);
            output.AppendByte ((byte)'m');
        }

        if (attr.Background == Color.None)
        {
            output.AppendAscii (EscSeqUtils.CSI);
            output.AppendAscii ("49m");
        }
        else if (Force16Colors)
        {
            output.AppendAscii (EscSeqUtils.CSI_SetBackgroundColor (attr.Background.GetAnsiColorCode ()));
        }
        else
        {
            output.AppendAscii (EscSeqUtils.CSI);
            output.AppendAscii ("48;2;");
            output.AppendInt (attr.Background.R);
            output.AppendByte ((byte)';');
            output.AppendInt (attr.Background.G);
            output.AppendByte ((byte)';');
            output.AppendInt (attr.Background.B);
            output.AppendByte ((byte)'m');
        }

        string styleChange = EscSeqUtils.CSI_BuildTextStyleChange (redrawTextStyle, attr.Style);

        if (styleChange.Length > 0)
        {
            output.AppendAscii (styleChange);
        }
    }

    /// <summary>
    ///     When overriden in derived class, positions the terminal draw cursor to the specified point on the screen.
    ///     Note, this does NOT update any internal cursor position state - that is the responsibility of the caller.
    /// </summary>
    /// <param name="screenPositionX">Column to move cursor to</param>
    /// <param name="screenPositionY">Row to move cursor to</param>
    /// <returns></returns>
    protected abstract bool SetCursorPositionImpl (int screenPositionX, int screenPositionY);

    /// <summary>
    ///     Output the contents of the <paramref name="output"/> to the console.
    /// </summary>
    /// <param name="output"></param>
    protected virtual void Write (StringBuilder output)
    {
        if (!CaptureOutput)
        {
            return;
        }

        if (_clearLastOutputPending)
        {
            _lastOutputStringBuilder.Clear ();
            _clearLastOutputPending = false;
        }

        _lastOutputStringBuilder.Append (output);
    }

    /// <summary>
    ///     PERF: Output pre-encoded UTF-8 bytes directly to the console.
    ///     Bypasses StringBuilder → string → byte[] conversion in the hot path.
    /// </summary>
    /// <param name="output">UTF-8 encoded bytes to write.</param>
    protected virtual void Write (ReadOnlySpan<byte> output)
    {
        // A legacy StringBuilder override may forward encoded bytes back to this overload.
        // Its re-entry reaches the original base capture sink, rather than the same override.
        if (_stringWriterType == typeof (OutputBase) || _forwardingLegacyWrite)
        {
            CaptureUtf8 (output);
            return;
        }

        WriteLegacyString (new StringBuilder (Encoding.UTF8.GetString (output)));
    }

    /// <summary>
    ///     Sends an already constructed raster or control sequence. The default preserves
    ///     the pre-#5650 StringBuilder sink for downstream output implementations.
    /// </summary>
    private protected virtual void WriteEncodedString (string output)
    {
        if (_stringWriterType == typeof (OutputBase) || _forwardingLegacyWrite)
        {
            CaptureText (output.AsSpan ());
            return;
        }

        WriteLegacyString (new StringBuilder (output));
    }

    // Covers both byte fallback and raster strings. Concrete built-in sinks also use this scope
    // so a StringBuilder override can forward bytes to their native implementation once.
    private protected void WriteLegacyString (StringBuilder output)
    {
        bool wasForwarding = _forwardingLegacyWrite;
        _forwardingLegacyWrite = true;

        try
        {
            Write (output);
        }
        finally
        {
            _forwardingLegacyWrite = wasForwarding;
        }
    }

    /// <summary>Captures a UTF-8 write when output capture is enabled.</summary>
    private protected void CaptureUtf8 (ReadOnlySpan<byte> output)
    {
        if (!CaptureOutput)
        {
            return;
        }

        CaptureText (Encoding.UTF8.GetString (output));
    }

    /// <summary>Captures decoded output when output capture is enabled.</summary>
    private protected void CaptureText (ReadOnlySpan<char> output)
    {
        if (!CaptureOutput)
        {
            return;
        }

        if (_clearLastOutputPending)
        {
            _lastOutputStringBuilder.Clear ();
            _clearLastOutputPending = false;
        }

        _lastOutputStringBuilder.Append (output);
    }

    /// <summary>
    ///     Builds ANSI escape sequences for the specified rectangular region of the buffer.
    /// </summary>
    /// <param name="buffer">The output buffer to build ANSI for.</param>
    /// <param name="startRow">The starting row (inclusive).</param>
    /// <param name="endRow">The ending row (exclusive).</param>
    /// <param name="startCol">The starting column (inclusive).</param>
    /// <param name="endCol">The ending column (exclusive).</param>
    /// <param name="output">The StringBuilder to append ANSI sequences to.</param>
    /// <param name="lastAttr">The last attribute used, for optimization.</param>
    /// <param name="includeCellPredicate">Predicate to determine which cells to include. If null, includes all cells.</param>
    /// <param name="addNewlines">Whether to add newlines between rows.</param>
    protected void BuildAnsiForRegion (IOutputBuffer buffer,
                                       int startRow,
                                       int endRow,
                                       int startCol,
                                       int endCol,
                                       StringBuilder output,
                                       ref Attribute? lastAttr,
                                       Func<int, int, bool>? includeCellPredicate = null,
                                       bool addNewlines = true)
    {
        var redrawTextStyle = TextStyle.None;
        string? lastUrl = null;

        for (int row = startRow; row < endRow; row++)
        {
            for (int col = startCol; col < endCol; col++)
            {
                if (includeCellPredicate != null && !includeCellPredicate (row, col))
                {
                    continue;
                }

                // Handle OSC 8 hyperlink state transitions
                string? cellUrl = buffer.GetCellUrl (col, row);

                if (cellUrl != lastUrl)
                {
                    if (lastUrl is { })
                    {
                        output.Append (EscSeqUtils.OSC_EndHyperlink ());
                    }

                    if (!string.IsNullOrEmpty (cellUrl))
                    {
                        output.Append (EscSeqUtils.OSC_StartHyperlink (cellUrl));
                    }

                    lastUrl = cellUrl;
                }

                Cell cell = buffer.Contents! [row, col];
                int outputWidth = -1;
                AppendCellAnsi (cell, output, ref lastAttr, ref redrawTextStyle, endCol, ref col, ref outputWidth);
            }

            // Close any open hyperlink at end of row
            if (lastUrl is { })
            {
                output.Append (EscSeqUtils.OSC_EndHyperlink ());
                lastUrl = null;
            }

            // Add newline at end of row if requested. Use a fixed '\n', NOT
            // StringBuilder.AppendLine () / Environment.NewLine: ToAnsi produces a portable
            // escape-sequence stream that must be byte-identical regardless of the OS it ran
            // on (golden snapshots, cross-platform diffing). Terminals map LF -> CRLF via the
            // ONLCR tty discipline, so a '\n' row break still recreates the screen correctly.
            if (addNewlines)
            {
                output.Append ('\n');
            }
        }

    }

    /// <summary>
    ///     Appends ANSI sequences for a single cell to the output.
    /// </summary>
    /// <param name="cell">The cell to append ANSI for.</param>
    /// <param name="output">The StringBuilder to append to.</param>
    /// <param name="lastAttr">The last attribute used, updated if the cell's attribute is different.</param>
    /// <param name="redrawTextStyle">The current text style for optimization.</param>
    /// <param name="maxCol">The maximum column, used for wide character handling.</param>
    /// <param name="currentCol">The current column, updated for wide characters.</param>
    /// <param name="outputWidth">The current output width, updated for wide characters.</param>
    protected void AppendCellAnsi (Cell cell,
                                   StringBuilder output,
                                   ref Attribute? lastAttr,
                                   ref TextStyle redrawTextStyle,
                                   int maxCol,
                                   ref int currentCol,
                                   ref int outputWidth)
    {
        Attribute? attribute = cell.Attribute;

        if (attribute.HasValue && attribute.Value != lastAttr)
        {
            lastAttr = attribute.Value;
            AppendOrWriteAttribute (output, attribute.Value, redrawTextStyle);
            redrawTextStyle = attribute.Value.Style;
        }

        string grapheme = cell.Grapheme;
        output.Append (grapheme);
        outputWidth++;

        if (grapheme.GetColumns () <= 1 || currentCol + 1 >= maxCol)
        {
            return;
        }

        currentCol++;
        outputWidth++;
    }

    private void AppendCellAnsi (Cell cell,
                                   Utf8Buffer output,
                                   ref Attribute? lastAttr,
                                   ref TextStyle redrawTextStyle,
                                   int maxCol,
                                   ref int currentCol,
                                   ref int outputWidth)
    {
        Attribute? attribute = cell.Attribute;

        // Add ANSI escape sequence for attribute change
        if (attribute.HasValue && attribute.Value != lastAttr)
        {
            lastAttr = attribute.Value;
            AppendOrWriteAttributeUtf8 (output, attribute.Value, redrawTextStyle);
            redrawTextStyle = attribute.Value.Style;
        }

        // Add the grapheme (Utf8Buffer.Append auto-detects ASCII vs Unicode)
        string grapheme = cell.Grapheme;
        output.Append (grapheme);
        outputWidth++;

        // Handle wide grapheme
        if (grapheme.GetColumns () <= 1 || currentCol + 1 >= maxCol)
        {
            return;
        }
        currentCol++; // Skip next cell for wide character
        outputWidth++;
    }

    /// <summary>
    ///     Generates an ANSI escape sequence string representation of the given <paramref name="buffer"/> contents.
    ///     This is the same output that would be written to the terminal to recreate the current screen contents.
    /// </summary>
    /// <param name="buffer">The output buffer to convert to ANSI.</param>
    /// <returns>A string containing ANSI escape sequences representing the buffer contents.</returns>
    public string ToAnsi (IOutputBuffer buffer)
    {
        // Legacy consoles don't support ANSI escape sequences
        // Return plain text representation instead
        if (IsLegacyConsole)
        {
            StringBuilder output = new ();

            for (var row = 0; row < buffer.Rows; row++)
            {
                for (var col = 0; col < buffer.Cols; col++)
                {
                    Cell cell = buffer.Contents! [row, col];
                    string grapheme = cell.Grapheme;
                    output.Append (grapheme);

                    // Handle wide grapheme
                    if (grapheme.GetColumns () > 1 && col + 1 < buffer.Cols)
                    {
                        col++; // Skip next cell for wide character
                    }
                }

                // Fixed '\n' (not Environment.NewLine) — keep legacy-console output portable too.
                output.Append ('\n');
            }

            return output.ToString ();
        }

        if (buffer is OutputBufferImpl outputBuffer2)
        {
            outputBuffer2.SyncAutoUrlsForAllRows ();
        }

        StringBuilder ansiOutput = new ();
        IReadOnlyList<Rectangle> rasterCellRectangles = GetRasterCellRectangles (buffer, excludeSixelOverlays: !UseKittyGraphics, isSnapshot: true);
        IReadOnlyList<RasterImageCommand> images = buffer.GetRasterImages ();
        IReadOnlyList<RasterImageCommand> frame = UseKittyGraphics ? images : SixelCompositor.Compose (images, buffer.Contents);
        bool wroteRasterImages = AppendRasterImageAnsi (frame, ansiOutput, renderAfterText: false);

        if (wroteRasterImages)
        {
            ansiOutput.Append (EscSeqUtils.CSI_SetCursorPosition (1, 1));
        }

        Attribute? lastAttr = null;

        if (rasterCellRectangles.Count > 0)
        {
            BuildAnsiForRegionSkippingRasterCoveredBlanks (buffer,
                                                           0,
                                                           buffer.Rows,
                                                           0,
                                                           buffer.Cols,
                                                           ansiOutput,
                                                           ref lastAttr,
                                                           rasterCellRectangles);
        }
        else
        {
            BuildAnsiForRegion (buffer, 0, buffer.Rows, 0, buffer.Cols, ansiOutput, ref lastAttr);
        }

        if (!UseKittyGraphics && images.Count > 0)
        {
            foreach (Point point in GetCoveredGlyphs (buffer, images, snapshot: true))
            {
                ansiOutput.Append (EscSeqUtils.CSI_SetCursorPosition (point.Y + 1, point.X + 1));
                EscSeqUtils.CSI_AppendResetForegroundColor (ansiOutput);
                EscSeqUtils.CSI_AppendResetBackgroundColor (ansiOutput);
                ansiOutput.Append (' ');
            }
        }

        AppendRasterImageAnsi (frame, ansiOutput, renderAfterText: true);

        return ansiOutput.ToString ();
    }

    private void BuildAnsiForRegionSkippingRasterCoveredBlanks (IOutputBuffer buffer,
                                                                int startRow,
                                                                int endRow,
                                                                int startCol,
                                                                int endCol,
                                                                StringBuilder output,
                                                                ref Attribute? lastAttr,
                                                                IReadOnlyList<Rectangle> rasterCellRectangles)
    {
        var redrawTextStyle = TextStyle.None;
        string? lastUrl = null;

        for (int row = startRow; row < endRow; row++)
        {
            for (int col = startCol; col < endCol; col++)
            {
                if (IsRasterCoveredBlankCell (buffer, row, col, rasterCellRectangles))
                {
                    if (lastUrl is { })
                    {
                        output.Append (EscSeqUtils.OSC_EndHyperlink ());
                        lastUrl = null;
                    }

                    continue;
                }

                output.Append (EscSeqUtils.CSI_SetCursorPosition (row + 1, col + 1));
                lastAttr = null;
                redrawTextStyle = TextStyle.None;

                for (; col < endCol; col++)
                {
                    if (IsRasterCoveredBlankCell (buffer, row, col, rasterCellRectangles))
                    {
                        col--;

                        break;
                    }

                    string? cellUrl = buffer.GetCellUrl (col, row);

                    if (cellUrl != lastUrl)
                    {
                        if (lastUrl is { })
                        {
                            output.Append (EscSeqUtils.OSC_EndHyperlink ());
                        }

                        if (!string.IsNullOrEmpty (cellUrl))
                        {
                            output.Append (EscSeqUtils.OSC_StartHyperlink (cellUrl));
                        }

                        lastUrl = cellUrl;
                    }

                    Cell cell = buffer.Contents! [row, col];
                    int outputWidth = -1;
                    AppendCellAnsi (cell, output, ref lastAttr, ref redrawTextStyle, endCol, ref col, ref outputWidth);
                }
            }

            if (lastUrl is { })
            {
                output.Append (EscSeqUtils.OSC_EndHyperlink ());
                lastUrl = null;
            }
        }

    }

    private void ClearRasterBlankCells (IOutputBuffer buffer, ref OutputDirtyState dirtyState)
    {
        if (buffer.Contents is null)
        {
            return;
        }

        foreach (RasterImageCommand command in buffer.GetRasterImages ())
        {
            bool repaint = command.IsDirty || command.AlwaysRender;

            // Sixel overlays intentionally preserve text. Clearing an unchanged Sixel
            // placement would erase it without a subsequent repaint.
            if (!UseKittyGraphics && (command.RenderAfterText || !repaint
                                      || (command.PreviousClip is null && !command.NeedsTransparentCellClear)))
            {
                continue;
            }

            bool clearAllCoveredBlanks = (UseKittyGraphics && repaint) || command.NeedsTransparentCellClear;

            foreach (Rectangle visibleCells in GetVisibleRasterCellRectangles (command))
            {
                Rectangle visible = Rectangle.Intersect (visibleCells, new Rectangle (0, 0, buffer.Cols, buffer.Rows));

                for (int row = visible.Y; row < visible.Bottom; row++)
                {
                    for (int col = visible.X; col < visible.Right; col++)
                    {
                        Cell cell = buffer.Contents [row, col];

                        if (!IsRasterOwnedBlankCell (cell)
                            || (!clearAllCoveredBlanks && !(UseKittyGraphics ? cell.IsDirty : command.PreviousClip?.Contains (col, row) == false)))
                        {
                            continue;
                        }

                        if (!SetCursorPositionImpl (col, row))
                        {
                            return;
                        }

                        WriteTransparentBlankCell ();
                        dirtyState.ClearCell (row, col);
                    }
                }
            }

            command.NeedsTransparentCellClear = false;
            command.PreviousClip = null;
        }
    }

    // Some terminals keep their text layer above even a later Sixel. Clear only
    // glyphs obscured by the overlay itself, never by the underlying image.
    private static IEnumerable<Point> GetCoveredGlyphs (IOutputBuffer buffer, IReadOnlyList<RasterImageCommand> images, bool snapshot)
    {
        if (buffer.Contents is not { } contents)
        {
            yield break;
        }

        Rectangle screen = new (0, 0, buffer.Cols, buffer.Rows);
        foreach (RasterImageCommand overlay in images)
        {
            if (!overlay.RenderAfterText || !(snapshot || overlay.IsDirty || overlay.AlwaysRender)
                || overlay.SixelCellPixelSize is not { Width: > 0, Height: > 0 } cell || overlay.Pixels is not { } pixels)
            {
                continue;
            }

            foreach (Rectangle part in GetVisibleRasterCellRectangles (overlay))
            {
                Rectangle visible = Rectangle.Intersect (screen, part);
                for (int row = visible.Top; row < visible.Bottom; row++)
                {
                    for (int col = visible.Left; col < visible.Right; col++)
                    {
                        if (IsBlankCell (contents [row, col]))
                        {
                            continue;
                        }

                        int left = (col - overlay.DestinationCells.Left) * cell.Width;
                        int top = (row - overlay.DestinationCells.Top) * cell.Height;
                        if (IsOpaque (pixels, left, top, cell))
                        {
                            yield return new Point (col, row);
                        }
                    }
                }
            }
        }
    }

    private static bool IsOpaque (Color [,] pixels, int left, int top, Size cell)
    {
        int right = Math.Min (left + cell.Width, pixels.GetLength (0));
        int bottom = Math.Min (top + cell.Height, pixels.GetLength (1));
        for (int x = left; x < right; x++)
        {
            for (int y = top; y < bottom; y++)
            {
                if (pixels [x, y].A != 255)
                {
                    return false;
                }
            }
        }

        return left < right && top < bottom;
    }

    private void WriteTransparentBlankCell ()
    {
        StringBuilder output = new ();
        EscSeqUtils.CSI_AppendResetForegroundColor (output);
        EscSeqUtils.CSI_AppendResetBackgroundColor (output);
        output.Append (' ');
        Write (output);
    }

    private static IReadOnlyList<Rectangle> GetRasterCellRectangles (IOutputBuffer buffer,
                                                                    bool excludeSixelOverlays = false,
                                                                    bool isSnapshot = false)
    {
        List<Rectangle> rectangles = [];
        Rectangle screen = new (0, 0, buffer.Cols, buffer.Rows);

        foreach (RasterImageCommand command in buffer.GetRasterImages ())
        {
            // Emit blanks under an overlay only when it will repaint over them in this pass.
            if (excludeSixelOverlays && command.RenderAfterText && (isSnapshot || command.IsDirty || command.AlwaysRender))
            {
                continue;
            }

            foreach (Rectangle visibleCells in GetVisibleRasterCellRectangles (command))
            {
                Rectangle visible = Rectangle.Intersect (visibleCells, screen);

                if (visible.Width > 0 && visible.Height > 0)
                {
                    rectangles.Add (visible);
                }
            }
        }

        return rectangles;
    }

    private static bool IsRasterCoveredBlankCell (IOutputBuffer buffer,
                                                 int row,
                                                 int col,
                                                 IReadOnlyList<Rectangle> rasterCellRectangles)
    {
        if (rasterCellRectangles.Count == 0 || buffer.Contents is null || !IsRasterOwnedBlankCell (buffer.Contents [row, col]))
        {
            return false;
        }

        foreach (Rectangle rectangle in rasterCellRectangles)
        {
            if (rectangle.Contains (col, row))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsBlankCell (Cell cell) => string.IsNullOrEmpty (cell.Grapheme) || cell.Grapheme == " ";

    // A raster image owns only its transparent (alpha-0) blank cells — those are what let the
    // terminal-composited image show through. A blank cell carrying an opaque background (e.g. a
    // View's shadow, or a colored fill) is intended overlay content and must be emitted so it paints
    // over the image (Sixel) or appears above the z=-1 placement (Kitty). See issue #5502.
    internal static bool IsRasterOwnedBlankCell (Cell cell) =>
        IsBlankCell (cell) && (cell.Attribute is not { } attribute || attribute.Background.A == 0);

    // Retire Kitty placements when an image disappears or changes placement mode.
    private void EmitVanishedKittyDeletes (IOutputBuffer buffer)
    {
        Dictionary<string, bool> currentSourceCrop = [];

        foreach (RasterImageCommand command in buffer.GetRasterImages ())
        {
            if (string.IsNullOrEmpty (command.Id))
            {
                continue;
            }

            currentSourceCrop [command.Id] = command.SourceRect is not null;
        }

        List<string> vanished = [];

        foreach ((string id, List<int> placedImageIds) in _placedKittyImageIds)
        {
            if (currentSourceCrop.TryGetValue (id, out bool usesSourceCrop) && !usesSourceCrop)
            {
                continue;
            }

            DeleteKittyPlacements (placedImageIds);
            vanished.Add (id);
        }

        foreach (string id in vanished)
        {
            _placedKittyImageIds.Remove (id);
            _placedKittyGeometry.Remove (id);
        }

        // Source-crop images are resident in the terminal; when one is gone from the buffer, delete the
        // image (which also drops its placements) and forget it so a future use re-transmits.
        List<string> vanishedSourceCrop = [];

        foreach ((string id, Color [,] _) in _kittyTransmittedImage)
        {
            if (currentSourceCrop.TryGetValue (id, out bool usesSourceCrop) && usesSourceCrop)
            {
                continue;
            }

            if (_kittyCurrentImageId.TryGetValue (id, out int residentImageId))
            {
                DeleteKittyImage (residentImageId);
            }

            vanishedSourceCrop.Add (id);
        }

        foreach (string id in vanishedSourceCrop)
        {
            _kittyTransmittedImage.Remove (id);
            _kittyTransmittedVersion.Remove (id);
            _kittyPlacementIds.Remove (id);
            _kittyCurrentImageId.Remove (id);
        }
    }

    private void DeleteKittyPlacements (List<int> imageIds)
    {
        foreach (int imageId in imageIds)
        {
            DeleteKittyImage (imageId);
        }
    }

    private void DeleteKittyImage (int imageId)
    {
        _kittyImagesTouchedThisFrame.Add (imageId);
        WriteEncodedString (KittyGraphicsEncoder.EncodeDeletePlacements (imageId));
    }

    // Derives the Kitty image id for the rectIndex-th visible fragment of a command. Fragment 0 uses
    // the command's base id (matching ImageView's pre-encoded payload); later fragments get distinct
    // ids so their data does not overwrite earlier fragments under a shared id.
    private static int GetKittyImageId (string commandId, int rectIndex) =>
        rectIndex == 0
            ? KittyGraphicsEncoder.GetImageId (commandId)
            : KittyGraphicsEncoder.GetImageId ($"{commandId}#{rectIndex}");

    private void RenderRasterImages (IOutputBuffer buffer,
                                     IReadOnlyList<RasterImageCommand> images,
                                     IReadOnlyList<RasterImageCommand> frame,
                                     bool renderAfterText)
    {
        for (var i = 0; i < frame.Count; i++)
        {
            RasterImageCommand command = frame [i];

            if (command.RenderAfterText != renderAfterText)
            {
                continue;
            }

            // Repaint the original image once after the last overlay leaves it.
            bool composited = !ReferenceEquals (command.Pixels, images [i].Pixels);

            if (!command.IsDirty && !command.AlwaysRender && !composited && !images [i].WasComposited)
            {
                continue;
            }

            bool trackKitty = UseKittyGraphics && !string.IsNullOrEmpty (command.Id);

            // Source-crop fast path: transmit the full image once and pan/zoom it with tiny placement
            // updates (a=p) showing a different crop, instead of re-transmitting the whole image every
            // frame. This is what keeps panning/zooming a static image flash-free for large images.
            if (trackKitty && command.SourceRect is { } sourceRect && command.Pixels is { })
            {
                RenderKittySourceCrop (command, sourceRect);
                command.IsDirty = false;

                continue;
            }

            // The destination fragments this frame. Re-placing each one (a=T with a stable placement
            // id) replaces it in place, so when the layout is unchanged from last frame the old pixels
            // stay visible until the new ones arrive — no blank, no flash. Only a changed layout needs
            // the prior placements deleted first, otherwise a resized/moved/re-fragmented image would
            // leave stale placements behind. Sixel needs no delete — redrawing the cells overwrites it.
            List<Rectangle> visibleRects = GetVisibleRasterCellRectangles (command).ToList ();

            bool geometryUnchanged = trackKitty
                                     && _placedKittyGeometry.TryGetValue (command.Id!, out List<Rectangle>? previousRects)
                                     && previousRects.SequenceEqual (visibleRects);

            if (trackKitty && !geometryUnchanged && _placedKittyImageIds.TryGetValue (command.Id!, out List<int>? previous))
            {
                DeleteKittyPlacements (previous);
            }

            List<int> placedImageIds = [];
            var rectIndex = 0;

            foreach (Rectangle visibleCells in visibleRects)
            {
                Size? cellPixelSize = UseKittyGraphics ? command.KittyNativeCellPixelSize : command.SixelCellPixelSize;

                if (!TryCropRasterImagePixels (command.Pixels!, command.DestinationCells, visibleCells, cellPixelSize, out Color [,] pixels))
                {
                    continue;
                }

                if (!UseKittyGraphics && cellPixelSize is { Width: > 0, Height: > 0 } cellPixels)
                {
                    int? cachedHeight = visibleCells == command.DestinationCells && command.EncodedSixel is not null ? command.EncodedSixelHeight : null;
                    SixelEncoder? encoder = command.PreparedSixelEncoder ?? command.Encoder;
                    int encodedHeight = cachedHeight ?? encoder?.GetPixelsHeight (pixels) ?? pixels.GetLength (1);
                    ClearPartialSixelCells (buffer, visibleCells, pixels.GetLength (0), encodedHeight, cellPixels);
                }

                int imageId = trackKitty ? GetKittyImageId (command.Id!, rectIndex) : 0;
                SetCursorPositionImpl (visibleCells.X, visibleCells.Y);
                if (trackKitty)
                {
                    _kittyImagesTouchedThisFrame.Add (imageId);
                }

                if (!UseKittyGraphics && this is AnsiOutput { AppModel: AppModel.Inline })
                {
                    TrackInlineSixelPlacement (visibleCells);
                }
                WriteEncodedString (GetRasterImageData (command, visibleCells, pixels, imageId));

                if (trackKitty)
                {
                    placedImageIds.Add (imageId);
                }

                rectIndex++;
            }

            if (trackKitty)
            {
                _placedKittyImageIds [command.Id!] = placedImageIds;
                _placedKittyGeometry [command.Id!] = visibleRects;
            }

            images [i].WasComposited = composited;
            images [i].IsDirty = false;
        }
    }

    // Text output skips raster-owned blanks. Clear the cells that the new Sixel leaves
    // partially uncovered before sending it so the previous frame cannot show through.
    private void ClearPartialSixelCells (IOutputBuffer buffer, Rectangle placement, int encodedWidth, int encodedHeight, Size cellPixels)
    {
        int rightEdge = placement.Left + encodedWidth / cellPixels.Width;
        int bottomEdge = placement.Top + encodedHeight / cellPixels.Height;
        Rectangle visible = Rectangle.Intersect (placement, new Rectangle (0, 0, buffer.Cols, buffer.Rows));

        if (buffer.Contents is not { } contents || visible.Width <= 0 || visible.Height <= 0)
        {
            return;
        }

        for (int row = visible.Top; row < visible.Bottom; row++)
        {
            int start = row < bottomEdge ? Math.Max (visible.Left, rightEdge) : visible.Left;

            for (int col = start; col < visible.Right; col++)
            {
                if (IsRasterOwnedBlankCell (contents [row, col]) && SetCursorPositionImpl (col, row))
                {
                    WriteTransparentBlankCell ();
                }
            }
        }
    }

    // Displays the command's image via Kitty placement crops. The full image is transmitted once (and only
    // re-transmitted when the pixels themselves change); each visible fragment is then shown with an a=p
    // placement that crops the corresponding source region. Reusing placement ids replaces them in place, so
    // a pan/zoom of a static image is a handful of tiny bytes — no per-frame pixel re-transmit, no flash.
    private void RenderKittySourceCrop (RasterImageCommand command, Rectangle sourceRect)
    {
        int idA = KittyGraphicsEncoder.GetImageId (command.Id!);
        int idB = KittyGraphicsEncoder.GetImageId (command.Id! + ":b");

        // Re-transmit when the pixels change — by reference (a new array) OR by version (a reused buffer with
        // new contents; the host bumps SourceVersion on every Image set, matching the legacy image-version
        // cache key). Either signal alone would miss one of those cases.
        bool hadTransmitted = _kittyTransmittedImage.TryGetValue (command.Id!, out Color [,]? transmitted);
        _kittyTransmittedVersion.TryGetValue (command.Id!, out int transmittedVersion);

        bool pixelsChanged = !hadTransmitted
                             || !ReferenceEquals (transmitted, command.Pixels)
                             || transmittedVersion != command.SourceVersion;

        _kittyCurrentImageId.TryGetValue (command.Id!, out int previousImageId);
        int imageId = previousImageId == 0 ? idA : previousImageId;

        if (pixelsChanged)
        {
            // Double-buffer: transmit the new pixels to the OTHER image id, so the image currently on
            // screen stays intact while the new one loads; the new placement is then drawn on top below.
            imageId = previousImageId == idA ? idB : idA;
            _kittyImagesTouchedThisFrame.Add (imageId);
            WriteEncodedString (new KittyGraphicsEncoder ().EncodeTransmit (command.Pixels!, imageId));
            _kittyTransmittedImage [command.Id!] = command.Pixels!;
            _kittyTransmittedVersion [command.Id!] = command.SourceVersion;
            _kittyCurrentImageId [command.Id!] = imageId;
        }

        List<int> placementIds = [];
        var index = 0;

        foreach (Rectangle visibleCells in GetVisibleRasterCellRectangles (command))
        {
            Rectangle srcSub = MapFragmentToSource (sourceRect, command.DestinationCells, visibleCells);
            int placementId = index + 1;
            SetCursorPositionImpl (visibleCells.X, visibleCells.Y);

            WriteEncodedString (KittyGraphicsEncoder.EncodePut (imageId, placementId, srcSub, visibleCells.Size, command.RenderAfterText));
            placementIds.Add (placementId);
            index++;
        }

        // The new image is now placed on top; delete the previous buffer (image + its placements). The old
        // pixels were visible right up to this point, so the swap never blanks.
        if (pixelsChanged && previousImageId != 0 && previousImageId != imageId)
        {
            DeleteKittyImage (previousImageId);
        }

        // Fewer fragments than last frame (e.g. a clip hole closed): delete the now-unused placements so
        // they do not linger.
        if (_kittyPlacementIds.TryGetValue (command.Id!, out List<int>? previousPlacements))
        {
            foreach (int pid in previousPlacements)
            {
                if (!placementIds.Contains (pid))
                {
                    _kittyImagesTouchedThisFrame.Add (imageId);
                    WriteEncodedString (KittyGraphicsEncoder.EncodeDeletePlacement (imageId, pid));
                }
            }
        }

        _kittyPlacementIds [command.Id!] = placementIds;
    }

    // Maps a visible destination fragment back to the source-image crop it should display, by proportion.
    // For the common un-clipped case the fragment equals the whole destination, so this returns sourceRect.
    // Internal for unit testing the rounding/clamp behavior.
    internal static Rectangle MapFragmentToSource (Rectangle sourceRect, Rectangle destinationCells, Rectangle fragment)
    {
        if (destinationCells.Width <= 0 || destinationCells.Height <= 0)
        {
            return sourceRect;
        }

        double relX = (fragment.X - destinationCells.X) / (double)destinationCells.Width;
        double relY = (fragment.Y - destinationCells.Y) / (double)destinationCells.Height;
        double relW = fragment.Width / (double)destinationCells.Width;
        double relH = fragment.Height / (double)destinationCells.Height;

        var x = (int)Math.Round (sourceRect.X + relX * sourceRect.Width);
        var y = (int)Math.Round (sourceRect.Y + relY * sourceRect.Height);
        int w = Math.Max (1, (int)Math.Round (relW * sourceRect.Width));
        int h = Math.Max (1, (int)Math.Round (relH * sourceRect.Height));

        // Rounding can push the far edge past the source (e.g. the last fragment rounds x up while width also
        // rounds up). Clamp so the emitted Kitty crop coordinates always stay within the resident image.
        x = Math.Clamp (x, sourceRect.X, Math.Max (sourceRect.X, sourceRect.Right - 1));
        y = Math.Clamp (y, sourceRect.Y, Math.Max (sourceRect.Y, sourceRect.Bottom - 1));
        w = Math.Clamp (w, 1, sourceRect.Right - x);
        h = Math.Clamp (h, 1, sourceRect.Bottom - y);

        return new Rectangle (x, y, w, h);
    }

    // Extracts the sub-rectangle of a full image (a Kitty source-crop command keeps the whole image in
    // Pixels). The rect is clamped to the image bounds; a rect that already covers the whole image returns
    // the source unchanged to avoid an allocation/copy.
    private static Color [,] CropPixelsToRect (Color [,] source, Rectangle rect)
    {
        int sourceWidth = source.GetLength (0);
        int sourceHeight = source.GetLength (1);

        int x = Math.Clamp (rect.X, 0, Math.Max (0, sourceWidth - 1));
        int y = Math.Clamp (rect.Y, 0, Math.Max (0, sourceHeight - 1));
        int width = Math.Clamp (rect.Width, 1, sourceWidth - x);
        int height = Math.Clamp (rect.Height, 1, sourceHeight - y);

        if (x == 0 && y == 0 && width == sourceWidth && height == sourceHeight)
        {
            return source;
        }

        Color [,] cropped = new Color [width, height];

        for (var cx = 0; cx < width; cx++)
        {
            for (var cy = 0; cy < height; cy++)
            {
                cropped [cx, cy] = source [x + cx, y + cy];
            }
        }

        return cropped;
    }

    private bool AppendRasterImageAnsi (IReadOnlyList<RasterImageCommand> frame, StringBuilder output, bool renderAfterText)
    {
        bool wroteRasterImages = false;

        foreach (RasterImageCommand command in frame)
        {
            if (command.RenderAfterText != renderAfterText)
            {
                continue;
            }

            bool useKittyIds = UseKittyGraphics && !string.IsNullOrEmpty (command.Id);
            var rectIndex = 0;

            // ToAnsi() recreates the current screen as a self-contained string, so it cannot rely on the
            // resident-image state the live source-crop path keeps. For a source-crop command (Pixels is the
            // full image) extract the visible crop first, so the export reflects the panned/zoomed region
            // rather than the whole source scaled into the destination.
            Color [,] sourcePixels = command.SourceRect is { } sourceRect
                                         ? CropPixelsToRect (command.Pixels!, sourceRect)
                                         : command.Pixels!;

            foreach (Rectangle visibleCells in GetVisibleRasterCellRectangles (command))
            {
                Size? cellPixelSize = UseKittyGraphics ? command.KittyNativeCellPixelSize : command.SixelCellPixelSize;

                if (!TryCropRasterImagePixels (sourcePixels, command.DestinationCells, visibleCells, cellPixelSize, out Color [,] pixels))
                {
                    continue;
                }

                int imageId = useKittyIds ? GetKittyImageId (command.Id!, rectIndex) : 0;
                output.Append (EscSeqUtils.CSI_SetCursorPosition (visibleCells.Y + 1, visibleCells.X + 1));
                output.Append (GetRasterImageData (command, visibleCells, pixels, imageId));
                wroteRasterImages = true;
                rectIndex++;
            }
        }

        return wroteRasterImages;
    }

    private string GetRasterImageData (RasterImageCommand command, Rectangle visibleCells, Color [,] pixels, int imageId)
    {
        if (UseKittyGraphics)
        {
            return GetRasterImageKittyData (command, visibleCells, pixels, imageId);
        }

        return GetRasterImageSixelData (command, visibleCells, pixels);
    }

    private static string GetRasterImageKittyData (RasterImageCommand command, Rectangle visibleCells, Color [,] pixels, int imageId)
    {
        // Equal z values leave placement order dependent on the terminal and image IDs.
        if (command.RenderAfterText)
        {
            return KittyGraphicsEncoder.EncodeOverlay (pixels, command.KittyNativeCellPixelSize is null ? visibleCells.Size : null, imageId);
        }

        // The pre-encoded payload carries the base image id and covers the whole destination, so it
        // only applies to fragment 0 rendered un-clipped.
        if (command.EncodedKitty is { } encodedKitty
            && visibleCells == command.DestinationCells
            && imageId == KittyGraphicsEncoder.GetImageId (command.Id!))
        {
            return encodedKitty;
        }

        KittyGraphicsEncoder encoder = new ();

        return command.KittyNativeCellPixelSize is not null
                   ? encoder.EncodeNativeSize (pixels, imageId)
                   : encoder.EncodeKitty (pixels, visibleCells.Width, visibleCells.Height, imageId);
    }

    private static string GetRasterImageSixelData (RasterImageCommand command, Rectangle visibleCells, Color [,] pixels)
    {
        if (command.EncodedSixel is { } encodedSixel && visibleCells == command.DestinationCells)
        {
            return encodedSixel;
        }

        if (command.PreparedSixelEncoder is { } preparedEncoder)
        {
            return preparedEncoder.EncodeWithPreparedPalette (pixels);
        }

        SixelEncoder encoder = command.Encoder ?? new ();

        return encoder.EncodeSixel (pixels);
    }

    private static IEnumerable<Rectangle> GetVisibleRasterCellRectangles (RasterImageCommand command)
    {
        if (command.Pixels is null || command.DestinationCells.Width <= 0 || command.DestinationCells.Height <= 0)
        {
            yield break;
        }

        if (command.Clip is null)
        {
            yield return command.DestinationCells;

            yield break;
        }

        foreach (Rectangle clipRect in command.Clip.GetRectangles ())
        {
            Rectangle visible = Rectangle.Intersect (command.DestinationCells, clipRect);

            if (visible.Width <= 0 || visible.Height <= 0)
            {
                continue;
            }

            yield return visible;
        }
    }

    private static bool TryCropRasterImagePixels (Color [,] source,
                                                 Rectangle destinationCells,
                                                 Rectangle visibleCells,
                                                 Size? sixelCellPixels,
                                                 out Color [,] pixels)
    {
        pixels = source;

        int sourceWidth = source.GetLength (0);
        int sourceHeight = source.GetLength (1);

        if (sourceWidth <= 0
            || sourceHeight <= 0
            || destinationCells.Width <= 0
            || destinationCells.Height <= 0
            || visibleCells.Width <= 0
            || visibleCells.Height <= 0)
        {
            return false;
        }

        int xStart = ScaleCellOffsetToPixels (visibleCells.X - destinationCells.X, destinationCells.Width, sourceWidth, sixelCellPixels?.Width);
        int xEnd = ScaleCellOffsetToPixels (visibleCells.Right - destinationCells.X, destinationCells.Width, sourceWidth, sixelCellPixels?.Width);
        int yStart = ScaleCellOffsetToPixels (visibleCells.Y - destinationCells.Y, destinationCells.Height, sourceHeight, sixelCellPixels?.Height);
        int yEnd = ScaleCellOffsetToPixels (visibleCells.Bottom - destinationCells.Y, destinationCells.Height, sourceHeight, sixelCellPixels?.Height);

        int width = xEnd - xStart;
        int height = yEnd - yStart;

        if (width <= 0 || height <= 0)
        {
            return false;
        }

        if (width == sourceWidth && height == sourceHeight)
        {
            pixels = source;

            return true;
        }

        pixels = new Color [width, height];

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                pixels [x, y] = source [xStart + x, yStart + y];
            }
        }

        return true;
    }

    private static int ScaleCellOffsetToPixels (int cellOffset, int cellCount, int pixelCount, int? cellPixels)
    {
        long offset = cellPixels is > 0 ? (long)cellOffset * cellPixels.Value : (long)cellOffset * pixelCount / cellCount;

        return (int)Math.Clamp (offset, 0, pixelCount);
    }

    /// <summary>
    ///     Writes buffered output to console, then clears the buffer and advances
    ///     <paramref name="lastCol"/> by <paramref name="outputWidth"/>.
    /// </summary>
    private void WriteToConsole (Utf8Buffer output, ref int lastCol, ref int outputWidth)
    {
        Write (output.AsSpan ());

        output.Clear ();
        lastCol += outputWidth;
        outputWidth = 0;
    }

    private static bool RowContainsUrls (IOutputBuffer buffer, int row, int cols)
    {
        for (int col = 0; col < cols; col++)
        {
            if (!string.IsNullOrEmpty (buffer.GetCellUrl (col, row)))
            {
                return true;
            }
        }

        return false;
    }

    private void InvalidateRowsWithUrlsIfStale (IOutputBuffer buffer, int rows, int cols)
    {
        int urlVersion = buffer is OutputBufferImpl outputBuffer2 ? outputBuffer2.UrlStateVersion : 0;

        if (!ReferenceEquals (_lastTrackedBuffer, buffer)
            || _lastTrackedRows != rows
            || _lastTrackedCols != cols
            || _lastTrackedUrlVersion != urlVersion)
        {
            _rowsWithUrls.Clear ();
            _lastTrackedBuffer = buffer;
            _lastTrackedRows = rows;
            _lastTrackedCols = cols;
            _lastTrackedUrlVersion = urlVersion;
        }
    }
}
