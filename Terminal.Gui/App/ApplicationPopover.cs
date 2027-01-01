using System.Runtime.ExceptionServices;
using Terminal.Gui.Tracing;

namespace Terminal.Gui.App;

/// <summary>
///     Helper class for support of <see cref="IPopoverView"/> views for <see cref="IApplication"/>. Held by
///     <see cref="IApplication.Popovers"/>
/// </summary>
/// <remarks>
///     Popover operations are single-threaded. The UI thread manages popovers during normal operation
///     and the disposing thread takes over during teardown.
/// </remarks>
public sealed class ApplicationPopover : IDisposable
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="ApplicationPopover"/> class.
    /// </summary>
    public ApplicationPopover () { }

    private readonly List<IPopoverView> _popovers = [];

    // Each Show publishes a new identity, even when it reuses the same view. Volatile and
    // CompareExchange let End capture and clear only that presentation across callbacks.
    // They do not synchronize registration, dismissal or other view operations.
    private PopoverPresentation? _activePopover;
    private readonly Stack<PopoverPresentation> _dismissing = new ();
    private IPopoverView? _pendingShow;

    private sealed class PopoverPresentation (IPopoverView view)
    {
        public IPopoverView View { get; } = view;
    }

    /// <inheritdoc/>
    public void Dispose ()
    {
        ExceptionDispatchInfo? failure = null;
        ApplicationImpl.RunCollectingFailure (() => Hide (), ref failure);

        // Disposing handlers can change the registration list.
        foreach (IDisposable disposable in _popovers.OfType<IDisposable> ().ToArray ())
        {
            ApplicationImpl.RunCollectingFailure (disposable.Dispose, ref failure);
        }

        _popovers.Clear ();
        _pendingShow = null;
        Volatile.Write (ref _activePopover, null);
        failure?.Throw ();
    }

    /// <summary>
    ///     The <see cref="IApplication"/> instance used by this instance.
    /// </summary>
    public IApplication? App { get; set; }

    /// <summary>
    ///     Raised when a popover is registered via <see cref="Register"/>.
    /// </summary>
    public event EventHandler<EventArgs<IPopoverView>>? PopoverRegistered;

    /// <summary>
    ///     Raised when a popover is de-registered via <see cref="DeRegister"/>.
    /// </summary>
    public event EventHandler<EventArgs<IPopoverView>>? PopoverDeRegistered;

    /// <summary>
    ///     De-registers <paramref name="popover"/> with the application. Use this to remove the popover and it's
    ///     keyboard bindings from the application.
    /// </summary>
    /// <remarks>
    ///     When a popover is registered, the View instance lifetime is managed by the application. Call
    ///     <see cref="DeRegister"/>
    ///     to manage the lifetime of the popover directly.
    ///     If <paramref name="popover"/> is the active popover, it is removed from the registry first, then hidden so the
    ///     region it covered is invalidated. Unregistering before <see cref="Hide"/> prevents a
    ///     <see cref="View.VisibleChanged"/> handler from calling <see cref="Show"/> during hide.
    /// </remarks>
    /// <param name="popover"></param>
    /// <returns></returns>
    public bool DeRegister (IPopoverView? popover)
    {
        if (popover is null || !IsRegistered (popover))
        {
            return false;
        }

        bool wasActive = GetActivePopover () == popover;

        // Unregister before Hide. Hide sets Visible=false and raises VisibleChanged.
        // A handler can call Show only while the popover is still registered.
        _popovers.Remove (popover);

        if (wasActive)
        {
            // Hide after unregister so the covered region is still invalidated (#5635).
            Hide (popover);
        }

        // A VisibleChanged handler may have re-registered via MakeVisible and restored
        // _activePopover. The caller asked to deregister.
        if (Volatile.Read (ref _activePopover) is { } presentation && presentation.View == popover)
        {
            Interlocked.CompareExchange (ref _activePopover, null, presentation);
        }

        _popovers.Remove (popover);

        PopoverDeRegistered?.Invoke (this, new EventArgs<IPopoverView> (popover));

        return true;
    }

    /// <summary>
    ///     Gets the active popover, if any.
    /// </summary>
    /// <remarks>
    ///     Note, the active pop over does not necessarily to be registered with the application.
    /// </remarks>
    /// <returns></returns>
    public IPopoverView? GetActivePopover () => Volatile.Read (ref _activePopover)?.View;

    /// <summary>
    ///     Causes the specified popover to be hidden.
    ///     If the popover is derived from <see cref="PopoverImpl"/>, this is the same as setting
    ///     <see cref="IPopoverView.Visible"/> to <see langword="false"/>.
    /// </summary>
    /// <param name="popover">If <see langword="null"/>, the active popover will be hidden.</param>
    public void Hide (IPopoverView? popover = null)
    {
        if (Volatile.Read (ref _activePopover) is not { } presentation || (popover is not null && presentation.View != popover))
        {
            return;
        }

        HidePresentation (presentation, requestQuit: false);
    }

    // A callback can reopen the same view. Only dismiss the presentation captured before the callback.
    internal Action<bool>? CaptureHideActivePopover ()
    {
        PopoverPresentation? presentation = Volatile.Read (ref _activePopover);

        return presentation is null ? null : requestQuit => HidePresentation (presentation, requestQuit);
    }

    private void HidePresentation (PopoverPresentation presentation, bool requestQuit)
    {
        if (!ReferenceEquals (Volatile.Read (ref _activePopover), presentation))
        {
            return;
        }

        // Quit can set Visible to false, which calls Hide again from PopoverImpl.OnVisibleChanged.
        _dismissing.Push (presentation);
        IPopoverView? pending = null;

        try
        {
            Dismiss (presentation, requestQuit);
        }
        finally
        {
            _dismissing.Pop ();

            if (_dismissing.Count == 0)
            {
                pending = _pendingShow;
                _pendingShow = null;
            }
        }

        // A failed dismissal discards the request so Show cannot mask the original exception.
        if (pending is null || !IsRegistered (pending))
        {
            return;
        }

        Show (pending);
    }

    private void Dismiss (PopoverPresentation presentation, bool requestQuit)
    {
        if (requestQuit && presentation.View is View { Visible: true } view && !QuitAllowsHide (view) && view.Visible)
        {
            return;
        }

        if (!ReferenceEquals (Interlocked.CompareExchange (ref _activePopover, null, presentation), presentation))
        {
            return;
        }

        presentation.View.Visible = false;

        if (presentation.View is not View popoverView)
        {
            return;
        }

        popoverView.App?.TopRunnableView?.SetNeedsDraw ();

        // A grab on a SubView survives setting Visible on the popover itself.
        if (popoverView.Visible || _pendingShow == presentation.View || App is not { Initialized: true, Mouse: ApplicationMouse mouse })
        {
            return;
        }

        mouse.UngrabMouseInHierarchy (popoverView);
    }

    /// <summary>
    ///     Indicates whether a popover has been registered or not.
    /// </summary>
    /// <param name="popover"></param>
    /// <returns></returns>
    public bool IsRegistered (IPopoverView? popover) => popover is { } && _popovers.Contains (popover);

    /// <summary>
    ///     Gets the list of popovers registered with the application.
    /// </summary>
    public IReadOnlyCollection<IPopoverView> Popovers => _popovers.AsReadOnly ();

    /// <summary>
    ///     Registers <paramref name="popover"/> with the application.
    ///     This enables the popover to receive keyboard events even when it is not active.
    /// </summary>
    /// <remarks>
    ///     When a popover is registered, the View instance lifetime is managed by the application. Call
    ///     <see cref="DeRegister"/>
    ///     to manage the lifetime of the popover directly.
    /// </remarks>
    /// <param name="popover"></param>
    /// <returns><paramref name="popover"/>, after it has been registered.</returns>
    public IPopoverView? Register (IPopoverView? popover)
    {
        if (popover is null || IsRegistered (popover))
        {
            return popover;
        }
        popover.Owner ??= App?.TopRunnable;

        if (popover is View popoverView)
        {
            if (popoverView.App is null)
            {
                popoverView.App = App;
            }
            else if (popoverView.App != App)
            {
                throw
                    new InvalidOperationException ("Popover views must be associated with the same application instance as the one they are registered with.");
            }
        }

        _popovers.Add (popover);

        PopoverRegistered?.Invoke (this, new EventArgs<IPopoverView> (popover));

        return popover;
    }

    /// <summary>
    ///     Shows a registered popover.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         To show a popover, call <see cref="Register"/> before calling this method.
    ///         To disable keyboard handling, call <see cref="DeRegister"/> or set
    ///         <see cref="IPopoverView.Enabled"/> to <see langword="false"/>.
    ///     </para>
    ///     <para>
    ///         During dismissal, a request to reopen the same popover or to show another while the original
    ///         is still active waits until dismissal returns normally. The latest request wins.
    ///         Once the original is no longer active, a different popover appears immediately.
    ///     </para>
    /// </remarks>
    /// <param name="popover">The registered popover to show.</param>
    public void Show (IPopoverView? popover)
    {
        if (!IsRegistered (popover))
        {
            throw new InvalidOperationException (@"Popovers must be registered before being shown.");
        }

        // Prevent re-show of a popover that was just dismissed by a mouse-press-outside event.
        // The dismiss logic in ApplicationMouse.RaiseMouseEvent sets DismissedByMousePress before recursing,
        // and the guard spans the entire press → release → click cycle. This prevents views beneath
        // the popover from re-opening the same popover during the click that dismissed it.
        if (popover is { } && App?.Mouse is ApplicationMouse { DismissedByMousePress: { } dismissed } && dismissed == popover)
        {
            return;
        }

        foreach (PopoverPresentation dismissing in _dismissing)
        {
            if (dismissing.View != popover && !ReferenceEquals (Volatile.Read (ref _activePopover), dismissing))
            {
                continue;
            }

            _pendingShow = popover;

            return;
        }

        // A newer synchronous request supersedes an earlier deferred one.
        _pendingShow = null;

        // If there's an existing popover, hide it.
        if (Volatile.Read (ref _activePopover) is { } previous)
        {
            previous.View.Visible = false;
            Interlocked.CompareExchange (ref _activePopover, null, previous);
        }

        if (popover is null)
        {
            return;
        }

        // Validation requires View cast (ViewportSettings, KeyBindings, BeginInit/EndInit)
        if (popover is View newPopover)
        {
            if (!newPopover.IsInitialized)
            {
                newPopover.App = App;
                newPopover.BeginInit ();
                newPopover.EndInit ();
            }

            if (!(newPopover.ViewportSettings.FastHasFlags (ViewportSettingsFlags.Transparent)
                  && newPopover.ViewportSettings.FastHasFlags (ViewportSettingsFlags.TransparentMouse)))
            {
                throw new InvalidOperationException ("Popovers must have ViewportSettings.Transparent and ViewportSettings.TransparentMouse set.");
            }

            if (newPopover.KeyBindings.GetFirstFromCommands (Command.Quit) is null)
            {
                throw new InvalidOperationException ("Popovers must have a key binding for Command.Quit.");
            }
        }

        Volatile.Write (ref _activePopover, new PopoverPresentation (popover));
        popover.Enabled = true;
        popover.Visible = true;
    }

    /// <summary>
    ///     INTERNAL: Called when the user presses a key. Dispatches the key to the active popover, if any,
    ///     otherwise to the popovers in the order they were registered. Inactive popovers only get hotkeys.
    /// </summary>
    /// <param name="key"></param>
    /// <returns></returns>
    internal bool DispatchKeyDownToActivePopover (Key key)
    {
        Trace.Keyboard ("Popovers", key, "Entry");

        // Do active first - Active gets all key down events.
        // Need View cast for keyboard dispatch - this is the app→view keyboard bridge
        IPopoverView? activePopover = GetActivePopover ();

        if (activePopover is not { Visible: true })
        {
            return false;
        }

        if (activePopover is View activePopoverView && activePopoverView.NewKeyDownEvent (key))
        {
            return true;
        }

        if (activePopover.Target is { } && activePopover.Target.TryGetTarget (out View? targetView) && targetView is MenuBarItem)
        {
            // HACK: If our owner is a MenuBarItem, we want to allow nav keys to propagate to the MenuBar so it can move focus to the previous MenuBarItem.
            return false;
        }

        // If the active popover didn't handle the key, try application-level hotkeys. This allows hotkeys to work even when a popover is open.
        bool? commandHandled = App?.Keyboard.InvokeCommandsBoundToKey (key);

        return commandHandled is true;
    }

    /// <summary>
    ///     INTERNAL: Hides a popover view if it supports the quit command and is currently visible. It checks for the
    ///     command's
    ///     support before hiding.
    /// </summary>
    /// <param name="visiblePopover">
    ///     The view that is being checked and potentially hidden based on its visibility and command
    ///     support.
    /// </param>
    internal static void HideWithQuitCommand (IPopoverView? visiblePopover)
    {
        if (visiblePopover is not View visiblePopoverView)
        {
            return;
        }

        if (visiblePopoverView.Visible && QuitAllowsHide (visiblePopoverView) && visiblePopoverView.Visible)
        {
            visiblePopoverView.Visible = false;
        }
    }

    private static bool QuitAllowsHide (View view) =>
        !view.GetSupportedCommands ().Contains (Command.Quit) || view.InvokeCommand (Command.Quit) is true;

    /// <summary>
    ///     INTERNAL: Dispatches <paramref name="key"/> to inactive popovers. Inactive popovers only get hotkeys.
    /// </summary>
    /// <param name="key"></param>
    /// <param name="activePopover">The popover that was active when <see cref="DispatchKeyDownToActivePopover"/> was called.</param>
    /// <returns></returns>
    internal bool DispatchKeyDownToInactivePopovers (Key key, IPopoverView? activePopover)
    {
        // Now try inactive Popovers. They only get hotkeys.

        bool? hotKeyHandled = null;

        foreach (IPopoverView popover in App?.Popovers?.Popovers.ToList () ?? [])
        {
            // Need View cast for keyboard dispatch
            if (popover == activePopover || popover is not View popoverView || (popover.Owner is { } && popover.Owner != App?.TopRunnable))
            {
                continue;
            }

            Trace.Keyboard ("Popovers", key, "InactiveDispatch", $"Sending to {popoverView.ToIdentifyingString ()}");

            popoverView.App ??= App;

            // Inactive only get hotkeys
            hotKeyHandled = popoverView.NewKeyDownEvent (key);

            Trace.Keyboard ("Popovers", key, "InactiveResult", $"{popoverView.ToIdentifyingString ()} returned {hotKeyHandled}");

            if (hotKeyHandled is true)
            {
                return true;
            }
        }

        return hotKeyHandled is true;
    }
}
