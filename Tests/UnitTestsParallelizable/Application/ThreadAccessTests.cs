// CoPilot - GPT-6.1 Sol
using System.Drawing;
using System.Text;
using Moq;

namespace ApplicationTests;

[Collection ("Application Tests")]
public class ThreadAccessTests
{
    [Fact]
    public void ApplicationAccess_DistinguishesUnavailableAndWrongThread ()
    {
        using IApplication app = Application.Create ();
        Assert.False (app.CheckAccess ());
        Assert.Throws<NotInitializedException> (() => app.VerifyAccess ());

        app.Init (DriverRegistry.Names.ANSI);
        Assert.True (app.CheckAccess ());
        app.VerifyAccess ();
        Assert.IsType<InvalidOperationException> (OnWorker (() => app.VerifyAccess ()));
        Assert.Null (OnWorker (() => Assert.False (app.CheckAccess ())));

        app.Dispose ();
        Assert.False (app.CheckAccess ());
        Assert.Throws<NotInitializedException> (() => app.VerifyAccess ());
    }

    [Fact]
    public void CustomApplication_CanOptIntoDiagnosticsWithoutNewRequiredMembers ()
    {
        Mock<IApplication> app = new ();
        app.SetupGet (a => a.Initialized).Returns (true);
        app.SetupGet (a => a.MainThreadId).Returns (Environment.CurrentManagedThreadId);
        Assert.True (app.Object.CheckAccess ());
        Assert.Throws<NotSupportedException> (() => app.Object.EnableThreadAccessChecks ());

        Mock<IApplication> capableApp = new ();
        capableApp.SetupGet (a => a.Initialized).Returns (true);
        capableApp.SetupGet (a => a.MainThreadId).Returns (Environment.CurrentManagedThreadId);
        capableApp.As<IApplicationThreadAccess> ().SetupProperty (a => a.ThreadAccessChecksEnabled);
        capableApp.Object.EnableThreadAccessChecks ();
        using View view = new () { App = capableApp.Object };
        Assert.IsType<InvalidOperationException> (OnWorker (() => view.Title = "worker"));
        view.App = null;
    }

    [Fact]
    public void ExplicitViewVerification_ChecksEvenWhenAutomaticChecksAreDisabled ()
    {
        using IApplication app = Application.Create ().Init (DriverRegistry.Names.ANSI);
        using View view = new () { App = app };
        Assert.Null (OnWorker (() => view.Title = "unchecked"));
        Assert.IsType<InvalidOperationException> (OnWorker (() => view.VerifyAccess ()));
        view.VerifyAccess ();
    }

    [Fact]
    public void PreInitAssociation_PermitsSetup_UntilTheApplicationEstablishesItsThread ()
    {
        using IApplication app = Application.Create ().EnableThreadAccessChecks ();
        using View view = new () { App = app };
        Assert.Null (OnWorker (() => view.Text = "setup"));
        app.Init (DriverRegistry.Names.ANSI);
        // Even a no-op setter must check before taking its equality shortcut.
        Assert.IsType<InvalidOperationException> (OnWorker (() => view.Text = "setup"));
        Assert.Equal ("setup", view.Text);
    }

    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void AutomaticCheck_OnUiThread_DoesNotAllocate (bool enabled)
    {
        using IApplication app = Application.Create ().EnableThreadAccessChecks (enabled).Init (DriverRegistry.Names.ANSI);
        using View view = new () { App = app };

        for (var iteration = 0; iteration < 10000; iteration++)
        {
            view.VerifyAccessIfEnabled ();
        }

        long before = GC.GetAllocatedBytesForCurrentThread ();

        for (var iteration = 0; iteration < 10000; iteration++)
        {
            view.VerifyAccessIfEnabled ();
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread () - before;
        Assert.Equal (0, allocated);
    }

    [Fact]
    public void WorkerDisposeView_FailsBeforeDisposalNotification ()
    {
        using IApplication app = CreateApp ();
        using View view = new () { App = app };
        var notified = false;
        view.Disposing += (_, _) => notified = true;
        Assert.IsType<InvalidOperationException> (OnWorker (view.Dispose));
        Assert.False (notified);
        view.Title = "usable after failed disposal";
        view.Dispose ();
        Assert.True (notified);
    }

    [Fact]
    public void ViewDisposal_AfterApplicationDisposal_DoesNotRecreateMouseServices ()
    {
        Mock<IApplication> app = new ();
        using View view = new ();
        // Codex - GPT-6
        View subView = new ();
        view.Add (subView);
        view.App = app.Object;
        view.Dispose ();
        Assert.True (subView.IsDisposed);
        app.VerifyGet (a => a.Mouse, Times.Never);
    }

    // Codex - GPT-6
    [Fact]
    public void WorkerDisposeMixedTree_FailsBeforeDisposalNotification ()
    {
        using IApplication app = CreateApp ();
        using View root = new ();
        root.Add (new View { App = app });
        var notified = false;
        root.Disposing += (_, _) => notified = true;

        Assert.IsType<InvalidOperationException> (OnWorker (root.Dispose));

        Assert.False (notified);
        Assert.Single (root.SubViews);
        Assert.False (root.IsDisposed);
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void WorkerLayoutInvalidation_RejectsMixedAssociationsBeforeChangingAnyFlags (bool checkedAncestor)
    {
        using IApplication app = CreateApp ();
        using View root = new () { App = checkedAncestor ? app : null };
        using IApplication preInit = Application.Create ();
        View subView = new () { App = checkedAncestor ? preInit : app };
        root.Add (subView);
        root.NeedsLayout = false;
        subView.NeedsLayout = false;
        View target = checkedAncestor ? subView : root;

        Assert.IsType<InvalidOperationException> (OnWorker (target.SetNeedsLayout));

        Assert.False (root.NeedsLayout);
        Assert.False (subView.NeedsLayout);
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void WorkerDrawInvalidation_RejectsMixedAssociationsBeforeChangingAnyFlags (bool checkedAncestor)
    {
        using IApplication app = CreateApp ();
        using IApplication preInit = Application.Create ();
        using View root = new () { Width = 10, Height = 5, App = checkedAncestor ? app : null };
        View subView = new () { Frame = new Rectangle (0, 0, 2, 1), App = checkedAncestor ? preInit : app };
        root.Add (subView);
        root.ClearNeedsDraw ();
        View target = checkedAncestor ? subView : root;

        Assert.IsType<InvalidOperationException> (OnWorker (() => target.SetNeedsDraw (new Rectangle (0, 0, 2, 1))));

        Assert.Equal (Rectangle.Empty, root.NeedsDrawRect);
        Assert.Equal (Rectangle.Empty, subView.NeedsDrawRect);
        Assert.False (root.SubViewNeedsDraw);
    }

    // Codex - GPT-6
    [Fact]
    public void WorkerDrawInvalidation_AllowsRegionsOutsideCheckedSubView ()
    {
        using IApplication app = CreateApp ();
        using View root = new () { Width = 10, Height = 5 };
        View subView = new () { Frame = new Rectangle (5, 0, 2, 1), App = app };
        root.Add (subView);
        root.ClearNeedsDraw ();
        Rectangle dirtyRegion = new (0, 0, 2, 1);

        Assert.Null (OnWorker (() => root.SetNeedsDraw (dirtyRegion)));

        Assert.Equal (dirtyRegion, root.NeedsDrawRect);
        Assert.Equal (Rectangle.Empty, subView.NeedsDrawRect);
    }

    // Codex - GPT-6
    [Theory]
    [InlineData ("Text")]
    [InlineData ("TextWithLayout")]
    [InlineData ("TextView.Text")]
    [InlineData ("Title")]
    [InlineData ("Visible")]
    [InlineData ("Enabled")]
    [InlineData ("CanFocus")]
    [InlineData ("X")]
    [InlineData ("Y")]
    [InlineData ("Width")]
    [InlineData ("Height")]
    [InlineData ("Frame")]
    [InlineData ("ViewportLocation")]
    [InlineData ("ViewportSize")]
    [InlineData ("ViewportSettings")]
    [InlineData ("SetContentWidth")]
    [InlineData ("SetContentHeight")]
    [InlineData ("SetContentSize")]
    [InlineData ("TextAlignment")]
    [InlineData ("VerticalTextAlignment")]
    [InlineData ("TextDirection")]
    [InlineData ("PreserveTrailingSpaces")]
    [InlineData ("HotKeySpecifier")]
    [InlineData ("Scheme")]
    [InlineData ("BorderStyle")]
    [InlineData ("Border.Thickness")]
    [InlineData ("Border.Settings")]
    [InlineData ("ShadowStyle")]
    public void WorkerSetter_RejectsCheckedAncestorBeforeChangingStateOrNotifying (string operation)
    {
        using IApplication app = CreateApp ();
        using IApplication preInit = Application.Create ();
        using View root = new () { App = app, Frame = new Rectangle (0, 0, 30, 15) };
        View bridge = new () { App = preInit, Frame = new Rectangle (0, 0, 25, 12) };
        View view = operation == "TextView.Text" ? new TextView () : new View ();
        root.Add (bridge);
        bridge.Add (view);
        view.Frame = new Rectangle (0, 0, 10, 5);
        view.SetContentSize (new Size (20, 20));
        view.Text = "before";
        view.Title = "before";

        if (operation == "TextWithLayout")
        {
            view.Width = Dim.Fill ();
        }

        root.BeginInit ();
        root.EndInit ();
        root.NeedsLayout = bridge.NeedsLayout = view.NeedsLayout = false;
        root.ClearNeedsDraw ();
        var notifications = 0;
        view.TextChanging += (_, _) => notifications++;
        view.TextChanged += (_, _) => notifications++;
        view.TitleChanging += (_, _) => notifications++;
        view.TitleChanged += (_, _) => notifications++;
        view.VisibleChanging += (_, _) => notifications++;
        view.VisibleChanged += (_, _) => notifications++;
        view.EnabledChanged += (_, _) => notifications++;
        view.CanFocusChanged += (_, _) => notifications++;
        view.WidthChanging += (_, _) => notifications++;
        view.HeightChanging += (_, _) => notifications++;
        view.FrameChanged += (_, _) => notifications++;
        view.ViewportChanged += (_, _) => notifications++;
        view.ContentSizeChanging += (_, _) => notifications++;
        view.ContentSizeChanged += (_, _) => notifications++;
        view.SchemeChanging += (_, _) => notifications++;
        view.SchemeChanged += (_, _) => notifications++;
        view.Border.ThicknessChanged += (_, _) => notifications++;

        (Action Mutate, Func<object?> Current) change = operation switch
        {
            "Text" or "TextWithLayout" => (() => view.Text = "after", () => view.Text),
            "TextView.Text" => (() => ((TextView)view).Text = "after", () => ((TextView)view).Text),
            "Title" => (() => view.Title = "after", () => view.Title),
            "Visible" => (() => view.Visible = false, () => view.Visible),
            "Enabled" => (() => view.Enabled = false, () => view.Enabled),
            "CanFocus" => (() => view.CanFocus = !view.CanFocus, () => view.CanFocus),
            "X" => (() => view.X = 2, () => view.X),
            "Y" => (() => view.Y = 2, () => view.Y),
            "Width" => (() => view.Width = 12, () => view.Width),
            "Height" => (() => view.Height = 6, () => view.Height),
            "Frame" => (() => view.Frame = new Rectangle (1, 1, 12, 6), () => view.Frame),
            "ViewportLocation" => (() => view.Viewport = view.Viewport with { X = 1 }, () => view.Viewport),
            "ViewportSize" => (() => view.Viewport = view.Viewport with { Width = 12 }, () => view.Viewport),
            "ViewportSettings" => (() => view.ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar, () => view.ViewportSettings),
            "SetContentWidth" => (() => view.SetContentWidth (30), () => view.GetContentSize ()),
            "SetContentHeight" => (() => view.SetContentHeight (30), () => view.GetContentSize ()),
            "SetContentSize" => (() => view.SetContentSize (new Size (30, 30)), () => view.GetContentSize ()),
            "TextAlignment" => (() => view.TextAlignment = Alignment.End, () => view.TextAlignment),
            "VerticalTextAlignment" => (() => view.VerticalTextAlignment = Alignment.End, () => view.VerticalTextAlignment),
            "TextDirection" => (() => view.TextDirection = TextDirection.TopBottom_LeftRight, () => view.TextDirection),
            "PreserveTrailingSpaces" => (() => view.PreserveTrailingSpaces = !view.PreserveTrailingSpaces, () => view.PreserveTrailingSpaces),
            "HotKeySpecifier" => (() => view.HotKeySpecifier = new Rune ('_'), () => view.HotKeySpecifier),
            "Scheme" => (() => view.SetScheme (new Scheme ()), () => view.HasScheme),
            "BorderStyle" => (() => view.BorderStyle = LineStyle.Double, () => view.BorderStyle),
            "Border.Thickness" => (() => view.Border.Thickness = new Thickness (1), () => view.Border.Thickness),
            "Border.Settings" => (() => view.Border.Settings |= BorderSettings.Tab, () => view.Border.Settings),
            "ShadowStyle" => (() => view.ShadowStyle = ShadowStyles.Opaque, () => view.ShadowStyle),
            _ => throw new ArgumentOutOfRangeException (nameof (operation))
        };

        object? before = change.Current ();
        string formatterText = view.TextFormatter.Text;
        Thickness borderThickness = view.Border.Thickness;
        Rectangle frame = view.Frame;

        Assert.IsType<InvalidOperationException> (OnWorker (change.Mutate));
        Assert.Equal (before, change.Current ());
        Assert.Equal (formatterText, view.TextFormatter.Text);
        Assert.Equal (borderThickness, view.Border.Thickness);
        Assert.Equal (frame, view.Frame);
        Assert.Equal (0, notifications);
        Assert.False (root.NeedsLayout);
        Assert.False (bridge.NeedsLayout);
        Assert.False (view.NeedsLayout);
        Assert.False (root.SubViewNeedsDraw);
        Assert.False (view.NeedsDraw);
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void WorkerTextMutation_OnlyChecksTheAffectedBranch (bool checkedDescendant)
    {
        using IApplication app = CreateApp ();
        using View root = new () { Frame = new Rectangle (0, 0, 20, 5) };
        View target = new () { Text = "before", Frame = new Rectangle (0, 0, 8, 2) };
        View associated = new () { App = app, Frame = new Rectangle (checkedDescendant ? 0 : 10, 0, 8, 2) };
        root.Add (target);
        (checkedDescendant ? target : root).Add (associated);

        Exception? error = OnWorker (() => target.Text = "after");

        if (checkedDescendant)
        {
            Assert.IsType<InvalidOperationException> (error);
            Assert.Equal ("before", target.Text);

            return;
        }

        Assert.Null (error);
        Assert.Equal ("after", target.Text);
    }

    // Codex - GPT-6
    [Fact]
    public void WorkerFrameMutation_RejectsAnIntersectingCheckedSiblingBeforeChangingGeometry ()
    {
        using IApplication app = CreateApp ();
        using View root = new () { Frame = new Rectangle (0, 0, 20, 5) };
        View target = new () { Frame = new Rectangle (0, 0, 5, 2) };
        View sibling = new () { App = app, Frame = new Rectangle (10, 0, 5, 2) };
        root.Add (target, sibling);
        Rectangle before = target.Frame;
        root.ClearNeedsDraw ();

        Assert.IsType<InvalidOperationException> (OnWorker (() => target.Frame = before with { X = 10 }));

        Assert.Equal (before, target.Frame);
        Assert.False (root.SubViewNeedsDraw);
        Assert.False (sibling.NeedsDraw);
    }

    // Codex - GPT-6
    [Fact]
    public void WorkerTextMutation_ObservesAssociationChangesAboveAnExplicitlyAssociatedBranch ()
    {
        using IApplication app = CreateApp ();
        using IApplication preInit = Application.Create ();
        using View root = new ();
        View branch = new () { App = preInit };
        View target = new ();
        root.Add (branch);
        branch.Add (target);

        Assert.Null (OnWorker (() => target.Text = "before"));
        root.App = app;
        Assert.IsType<InvalidOperationException> (OnWorker (() => target.Text = "denied"));
        Assert.Equal ("before", target.Text);

        root.App = null;
        Assert.Null (OnWorker (() => target.Text = "after"));
        Assert.Equal ("after", target.Text);
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void WorkerFocusTransition_DoesNotNotifyOrMutateCheckedSubView (bool losingFocus)
    {
        using IApplication app = CreateApp ();
        using View root = new () { CanFocus = true };
        View subView = new () { CanFocus = true, App = app };
        root.Add (subView);

        if (losingFocus)
        {
            root.SetFocus ();
            Assert.True (subView.HasFocus);
        }

        var notified = false;
        subView.HasFocusChanging += (_, _) => notified = true;

        Assert.IsType<InvalidOperationException> (OnWorker (() => root.HasFocus = !losingFocus));

        Assert.False (notified);
        Assert.Equal (losingFocus, subView.HasFocus);
        Assert.Equal (losingFocus, root.HasFocus);
    }

    [Theory]
    [InlineData ("Text")]
    [InlineData ("Title")]
    [InlineData ("Visible")]
    [InlineData ("Enabled")]
    [InlineData ("X")]
    [InlineData ("Y")]
    [InlineData ("Width")]
    [InlineData ("Height")]
    [InlineData ("Frame")]
    [InlineData ("Viewport")]
    [InlineData ("ViewportSettings")]
    [InlineData ("ContentSizeTracksViewport")]
    [InlineData ("SetContentWidth")]
    [InlineData ("SetContentHeight")]
    [InlineData ("SetContentSize")]
    [InlineData ("CanFocus")]
    [InlineData ("HasFocus")]
    [InlineData ("TabStop")]
    [InlineData ("SetFocus")]
    [InlineData ("AdvanceFocus")]
    [InlineData ("ClearFocus")]
    [InlineData ("FocusDeepest")]
    [InlineData ("Layout")]
    [InlineData ("SetRelativeLayout")]
    [InlineData ("SetNeedsLayout")]
    [InlineData ("SetNeedsDraw")]
    [InlineData ("SetNeedsDrawRegion")]
    public void WorkerMutation_FailsBeforeStateOrEventsChange (string operation)
    {
        using IApplication app = CreateApp ();
        using View view = new () { Id = "subject", Text = "before", Title = "before", CanFocus = true, Width = 10, Height = 5, App = app };
        view.SetContentSize (new Size (20, 20));
        view.NeedsLayout = false;
        view.ClearNeedsDraw ();
        Rectangle frame = view.Frame;
        Rectangle viewport = view.Viewport;
        Pos x = view.X;
        Pos y = view.Y;
        Dim width = view.Width;
        Dim height = view.Height;
        TabBehavior? tabStop = view.TabStop;
        var events = 0;
        view.TextChanging += (_, _) => events++;
        view.TextChanged += (_, _) => events++;
        view.TitleChanging += (_, _) => events++;
        view.TitleChanged += (_, _) => events++;
        view.VisibleChanging += (_, _) => events++;
        view.VisibleChanged += (_, _) => events++;
        view.EnabledChanged += (_, _) => events++;
        view.WidthChanging += (_, _) => events++;
        view.WidthChanged += (_, _) => events++;
        view.HeightChanging += (_, _) => events++;
        view.HeightChanged += (_, _) => events++;
        view.FrameChanged += (_, _) => events++;
        view.ViewportChanged += (_, _) => events++;
        view.CanFocusChanged += (_, _) => events++;
        view.HasFocusChanging += (_, _) => events++;
        view.HasFocusChanged += (_, _) => events++;
        view.AdvancingFocus += (_, _) => events++;
        view.ContentSizeChanging += (_, _) => events++;
        view.ContentSizeChanged += (_, _) => events++;

        InvalidOperationException error = Assert.IsType<InvalidOperationException> (OnWorker (Mutate));

        Assert.Contains ("subject", error.Message);
        Assert.Contains (operation == "SetNeedsDrawRegion" ? "SetNeedsDraw" : operation, error.Message);
        Assert.Contains ("expected thread " + app.MainThreadId, error.Message);
        Assert.Contains ("current thread", error.Message);
        Assert.Equal (0, events);
        Assert.Equal ("before", view.Text);
        Assert.Equal ("before", view.Title);
        Assert.True (view.Visible);
        Assert.True (view.Enabled);
        Assert.True (view.CanFocus);
        Assert.False (view.HasFocus);
        Assert.Equal (tabStop, view.TabStop);
        Assert.Same (x, view.X);
        Assert.Same (y, view.Y);
        Assert.Same (width, view.Width);
        Assert.Same (height, view.Height);
        Assert.Equal (frame, view.Frame);
        Assert.Equal (viewport, view.Viewport);
        Assert.Equal (ViewportSettingsFlags.None, view.ViewportSettings);
        Assert.Equal (new Size (20, 20), view.GetContentSize ());
        Assert.False (view.NeedsLayout);
        Assert.False (view.NeedsDraw);

        return;

        void Mutate ()
        {
            switch (operation)
            {
                case "Text": view.Text = "after"; break;
                case "Title": view.Title = "after"; break;
                case "Visible": view.Visible = false; break;
                case "Enabled": view.Enabled = false; break;
                case "X": view.X = 2; break;
                case "Y": view.Y = 2; break;
                case "Width": view.Width = 12; break;
                case "Height": view.Height = 6; break;
                case "Frame": view.Frame = new Rectangle (1, 1, 12, 6); break;
                case "Viewport": view.Viewport = view.Viewport with { X = 1 }; break;
                case "ViewportSettings": view.ViewportSettings = ViewportSettingsFlags.AllowNegativeX; break;
                case "ContentSizeTracksViewport": view.ContentSizeTracksViewport = true; break;
                case "SetContentWidth": view.SetContentWidth (30); break;
                case "SetContentHeight": view.SetContentHeight (30); break;
                case "SetContentSize": view.SetContentSize (new Size (30, 30)); break;
                case "CanFocus": view.CanFocus = false; break;
                case "HasFocus": view.HasFocus = true; break;
                case "TabStop": view.TabStop = TabBehavior.NoStop; break;
                case "SetFocus": view.SetFocus (); break;
                case "AdvanceFocus": view.AdvanceFocus (NavigationDirection.Forward, null); break;
                case "ClearFocus": view.ClearFocus (); break;
                case "FocusDeepest": view.FocusDeepest (NavigationDirection.Forward, null); break;
                case "Layout": view.Layout (); break;
                case "SetRelativeLayout": view.SetRelativeLayout (new Size (80, 25)); break;
                case "SetNeedsLayout": view.SetNeedsLayout (); break;
                case "SetNeedsDraw": view.SetNeedsDraw (); break;
                case "SetNeedsDrawRegion": view.SetNeedsDraw (new Rectangle (0, 0, 1, 1)); break;
                default: throw new ArgumentOutOfRangeException (nameof (operation));
            }
        }
    }

    [Theory]
    [InlineData (false, true)]
    [InlineData (true, false)]
    [InlineData (false, false)]
    public void HiddenAndDisabledViews_RemainAssociated (bool visible, bool enabled)
    {
        using IApplication app = CreateApp ();
        using View root = new () { App = app };
        View view = new () { Visible = visible, Enabled = enabled };
        root.Add (view);
        Assert.IsType<InvalidOperationException> (OnWorker (() => view.Text = "worker"));
        Assert.IsType<InvalidOperationException> (OnWorker (view.SetNeedsDraw));
        view.Text = "UI";
        Assert.Equal ("UI", view.Text);
    }

    [Fact]
    public void HierarchyMutations_FailBeforeCollectionsOrEventsChange ()
    {
        using IApplication app = CreateApp ();
        using View root = new () { App = app };
        View first = new ();
        View second = new ();
        using View extra = new ();
        root.Add (first, second);
        var events = 0;
        root.SubViewAdding += (_, _) => events++;
        root.SubViewAdded += (_, _) => events++;
        first.SuperViewChanging += (_, _) => events++;
        root.SubViewRemoved += (_, _) => events++;

        Action [] mutations =
        [
            () => root.Add (extra), () => root.AddAt (0, extra), () => root.Remove (first),
            () => root.RemoveAll (), () => root.RemoveAll<View> (), () => root.MoveSubViewToEnd (first),
            () => root.MoveSubViewToStart (second), () => root.MoveSubViewTowardsStart (second),
            () => root.MoveSubViewTowardsEnd (first)
        ];

        foreach (Action mutation in mutations)
        {
            Assert.IsType<InvalidOperationException> (OnWorker (mutation));
            Assert.Equal ([first, second], root.SubViews);
            Assert.Same (root, first.SuperView);
            Assert.Null (extra.SuperView);
            Assert.Equal (0, events);
        }
    }

    // Codex - GPT-6
    [Theory]
    [InlineData ("AddAt")]
    [InlineData ("Remove")]
    [InlineData ("RemoveAll")]
    [InlineData ("RemoveAllOfType")]
    [InlineData ("Reorder")]
    public void WorkerHierarchyMutation_RejectsCheckedSiblingBeforeChangingHierarchy (string operation)
    {
        using IApplication app = CreateApp ();
        using View root = new () { Frame = new Rectangle (0, 0, 20, 8) };
        View target = new () { Frame = new Rectangle (0, 0, 5, 2) };
        View sibling = new () { App = app, Frame = new Rectangle (2, 0, 5, 2) };
        using View incoming = new ();
        root.Add (target, sibling);
        root.NeedsLayout = target.NeedsLayout = sibling.NeedsLayout = false;
        root.ClearNeedsDraw ();
        var events = 0;
        root.SubViewAdding += (_, _) => events++;
        root.SubViewAdded += (_, _) => events++;
        root.SubViewRemoved += (_, _) => events++;
        target.SuperViewChanging += (_, _) => events++;
        incoming.SuperViewChanging += (_, _) => events++;

        Action mutation = operation switch
        {
            "AddAt" => () => root.AddAt (0, incoming),
            "Remove" => () => root.Remove (target),
            "RemoveAll" => () => root.RemoveAll (),
            "RemoveAllOfType" => () => root.RemoveAll<View> (),
            "Reorder" => () => root.MoveSubViewToEnd (target),
            _ => throw new ArgumentOutOfRangeException (nameof (operation))
        };

        Assert.IsType<InvalidOperationException> (OnWorker (mutation));
        Assert.Equal ([target, sibling], root.SubViews);
        Assert.Same (root, target.SuperView);
        Assert.Same (root, sibling.SuperView);
        Assert.Null (incoming.SuperView);
        Assert.Equal (0, events);
        Assert.False (root.NeedsLayout);
        Assert.False (root.SubViewNeedsDraw);
    }

    // Codex - GPT-6
    [Fact]
    public void WorkerAddBatch_RejectsLaterCheckedViewBeforeAddingFirstView ()
    {
        using IApplication app = CreateApp ();
        using View root = new ();
        using View first = new ();
        using View second = new () { App = app };

        Assert.IsType<InvalidOperationException> (OnWorker (() => root.Add (first, second)));

        Assert.Empty (root.SubViews);
        Assert.Null (first.SuperView);
        Assert.Null (second.SuperView);
    }

    // Codex - GPT-6
    [Fact]
    public void WorkerAdvanceFocus_RejectsCheckedAncestorBeforeNavigationEvent ()
    {
        using IApplication app = CreateApp ();
        using IApplication preInit = Application.Create ();
        using View root = new () { App = app, CanFocus = true };
        View target = new () { App = preInit, CanFocus = true };
        View focusable = new () { CanFocus = true };
        target.Add (focusable);
        root.Add (target);
        var notified = false;
        target.AdvancingFocus += (_, _) => notified = true;

        Assert.IsType<InvalidOperationException> (OnWorker (() => target.AdvanceFocus (NavigationDirection.Forward, TabBehavior.TabStop)));

        Assert.False (notified);
        Assert.False (focusable.HasFocus);
    }

    // Codex - GPT-6
    [Fact]
    public void WorkerDispose_RejectsCheckedAncestorBeforeDisposingOrDetaching ()
    {
        using IApplication app = CreateApp ();
        using IApplication preInit = Application.Create ();
        using View root = new () { App = app };
        View target = new () { App = preInit };
        View subView = new ();
        root.Add (target);
        target.Add (subView);
        root.NeedsLayout = target.NeedsLayout = false;
        var notifying = 0;
        target.Disposing += (_, _) => notifying++;

        Assert.IsType<InvalidOperationException> (OnWorker (target.Dispose));

        Assert.Equal (0, notifying);
        Assert.False (target.IsDisposed);
        Assert.Same (target, subView.SuperView);
        Assert.False (subView.IsDisposed);

        root.Remove (target);
        target.Dispose ();
        Assert.Equal (1, notifying);
        Assert.True (subView.IsDisposed);
    }

    // Codex - GPT-6
    [Fact]
    public void WorkerEndInit_RejectsCheckedAncestorBeforeChangingInitializedState ()
    {
        using IApplication app = CreateApp ();
        using IApplication preInit = Application.Create ();
        using View root = new () { App = app };
        View target = new () { App = preInit };
        root.Add (target);
        target.BeginInit ();
        var initialized = 0;
        target.Initialized += (_, _) => initialized++;

        Assert.IsType<InvalidOperationException> (OnWorker (target.EndInit));

        Assert.False (target.IsInitialized);
        Assert.Equal (0, initialized);
        target.EndInit ();
        Assert.True (target.IsInitialized);
        Assert.Equal (1, initialized);
    }

    [Fact]
    public void ApplicationAssociation_CannotBeClearedOrReplacedFromWorker ()
    {
        using IApplication app = CreateApp ();
        using IApplication other = CreateApp ();
        using View view = new () { App = app };
        Assert.IsType<InvalidOperationException> (OnWorker (() => view.App = null));
        Assert.IsType<InvalidOperationException> (OnWorker (() => view.App = other));
        Assert.Same (app, view.App);
        view.App = null;
        Assert.Null (OnWorker (() => view.Text = "detached"));
        view.App = other;
        view.Text = "reassociated";
    }

    [Fact]
    public void DestinationAndExplicitlyAssociatedSubViews_AreCheckedBeforeAdding ()
    {
        using IApplication app = CreateApp ();
        using View root = new ();
        using View view = new () { App = app };
        Assert.IsType<InvalidOperationException> (OnWorker (() => root.Add (view)));
        Assert.Empty (root.SubViews);
        Assert.Null (view.SuperView);
        root.Add (view);

        Assert.IsType<InvalidOperationException> (OnWorker (() => root.App = app));
        Assert.Null (root.App);
    }

    [Fact]
    public void DetachedTree_CanBePreparedOnWorkerAndAddedOnUiThread ()
    {
        using IApplication app = CreateApp ();
        using View root = new () { App = app };
        View tree = new ();
        Assert.Null (OnWorker (() =>
                             {
                                 tree.Title = "prepared";
                                 tree.Add (new Label { Text = "result" });
                             }));
        root.Add (tree);
        Assert.IsType<InvalidOperationException> (OnWorker (() => tree.Text = "bound"));
        root.Remove (tree);
        Assert.Null (OnWorker (() => tree.Text = "removed"));
        tree.Dispose ();
    }

    [Fact]
    public void RemovedView_WithExplicitApp_RemainsAssociated ()
    {
        using IApplication app = CreateApp ();
        using View root = new () { App = app };
        using View view = new () { App = app };
        root.Add (view);
        root.Remove (view);
        Assert.IsType<InvalidOperationException> (OnWorker (() => view.Text = "still bound"));
    }

    [Fact]
    public void Diagnostics_AreIndependentBetweenApplications ()
    {
        using IApplication checkedApp = CreateApp ();
        using IApplication uncheckedApp = Application.Create ().Init (DriverRegistry.Names.ANSI);
        using View checkedView = new () { App = checkedApp };
        using View uncheckedView = new () { App = uncheckedApp };
        Assert.IsType<InvalidOperationException> (OnWorker (() => checkedView.Title = "checked"));
        Assert.Null (OnWorker (() => uncheckedView.Title = "unchecked"));
        checkedApp.EnableThreadAccessChecks (false);
        Assert.Null (OnWorker (() => checkedView.Title = "disabled"));
    }

    [Fact]
    public void SessionEnd_DoesNotDetachViews_AndDisposalEndsAffinity ()
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new () { Id = "owner" };
        SessionToken owner = app.Begin (runnable)!;
        InvalidOperationException error = Assert.IsType<InvalidOperationException> (OnWorker (() => runnable.Title = "worker"));
        Assert.Contains ("Runnable (Id='owner')", error.Message);
        Assert.Contains ("session " + owner.Id, error.Message);
        app.End (owner);
        Assert.Same (app, runnable.App);
        Assert.IsType<InvalidOperationException> (OnWorker (() => runnable.Title = "ended"));
        runnable.Title = "correct thread, ended owner";
        app.Dispose ();
        Assert.Null (OnWorker (() => runnable.Title = "application unavailable"));
    }

    [Fact]
    public void AdornmentAndPopoverViews_UseTheirEffectiveApplication ()
    {
        using IApplication app = CreateApp ();
        using View view = new () { App = app };
        View borderView = view.Border.GetOrCreateView ();
        Assert.Same (app, borderView.App);
        Assert.IsType<InvalidOperationException> (OnWorker (() => borderView.Title = "border"));
        borderView.Title = "UI border";
        Assert.Equal ("UI border", borderView.Title);
        using PopoverMenu popover = new ();
        app.Popovers!.Register (popover);
        Assert.IsType<InvalidOperationException> (OnWorker (() => popover.Title = "popover"));
        popover.Title = "UI popover";
        Assert.Equal ("UI popover", popover.Title);
        app.Popovers.DeRegister (popover);
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void ExternalAdornmentTrees_ResolveApplicationAfterOwnerChanges (bool constructedDirectly)
    {
        using IApplication app = CreateApp ();
        using View owner = new ();
        Border adornment = new ();
        if (!constructedDirectly)
        {
            adornment.Parent = owner;
        }

        using AdornmentView adornmentView = constructedDirectly ? new AdornmentView (adornment) : adornment.GetOrCreateView ();
        View subView = new ();
        adornmentView.Add (subView);

        Assert.Null (OnWorker (() => subView.Text = "detached"));
        owner.App = app;
        adornment.Parent = owner;

        Assert.Same (app, adornmentView.App);
        Assert.IsType<InvalidOperationException> (OnWorker (() => adornmentView.Title = "wrong thread"));
        Assert.IsType<InvalidOperationException> (OnWorker (() => subView.Text = "wrong thread"));
        Assert.Equal ("detached", subView.Text);

        adornment.Parent = null;
        Assert.Null (OnWorker (() => subView.Text = "detached again"));
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void Begin_ValidatesExistingApplicationsBeforeClearingResultOrNotifying (bool associateSubView)
    {
        using IApplication source = CreateApp ();
        using Runnable runnable = new () { Result = "saved" };

        if (associateSubView)
        {
            runnable.Add (new View { App = source });
        }
        else
        {
            runnable.App = source;
        }

        var notified = false;
        runnable.IsRunningChanging += (_, _) => notified = true;

        Assert.IsType<InvalidOperationException> (OnWorker (() =>
                                                          {
                                                              using IApplication destination = CreateApp ();
                                                              destination.Begin (runnable);
                                                          }));

        Assert.Equal ("saved", runnable.Result);
        Assert.False (notified);
        Assert.False (runnable.IsRunning);
    }

    // Codex - GPT-6
    [Fact]
    public void Run_RejectsWorkerForAlreadyBegunSession ()
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        SessionToken token = app.Begin (runnable)!;
        app.StopAfterFirstIteration = true;

        try
        {
            Assert.IsType<InvalidOperationException> (OnWorker (() => app.Run (runnable)));
            Assert.Same (runnable, token.Runnable);
            Assert.True (runnable.IsRunning);
        }
        finally
        {
            app.End (token);
        }
    }

    [Theory]
    [InlineData ("Parent")]
    [InlineData ("Thickness")]
    [InlineData ("GetOrCreateView")]
    public void AdornmentMutation_FailsBeforeChangingOwnerThicknessOrLazyView (string operation)
    {
        using IApplication app = CreateApp ();
        using View view = new () { App = app };
        Assert.Null (view.Border.View);
        Thickness thickness = view.Border.Thickness;
        var notified = false;
        view.Border.ThicknessChanged += (_, _) => notified = true;

        Assert.IsType<InvalidOperationException> (OnWorker (() =>
                                                          {
                                                              switch (operation)
                                                              {
                                                                  case "Parent": view.Border.Parent = null; break;
                                                                  case "Thickness": view.Border.Thickness = new Thickness (1); break;
                                                                  case "GetOrCreateView": view.Border.GetOrCreateView (); break;
                                                              }
                                                          }));

        Assert.Same (view, view.Border.Parent);
        Assert.Equal (thickness, view.Border.Thickness);
        Assert.Null (view.Border.View);
        Assert.False (notified);
    }

    [Fact]
    public void BeginOnlyAndNestedSessions_AcceptUiUpdatesAndRejectWorkerMutations ()
    {
        using IApplication app = CreateApp ();
        using Runnable outer = new ();
        using Runnable inner = new ();
        SynchronizationContext? before = SynchronizationContext.Current;
        SessionToken outerOwner = app.Begin (outer)!;
        SessionToken innerOwner = app.Begin (inner)!;

        try
        {
            Assert.Same (before, SynchronizationContext.Current);
            outer.Visible = false;
            outer.Title = "hidden outer";
            inner.Title = "inner";
            Assert.IsType<InvalidOperationException> (OnWorker (() => outer.Title = "worker"));
            Assert.IsType<InvalidOperationException> (OnWorker (() => inner.Title = "worker"));
        }
        finally
        {
            app.End (innerOwner);
            app.End (outerOwner);
        }
    }

    [Fact]
    public void Dispatches_RunWithDiagnostics_AndEndedOwnerIsCanceled ()
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        SessionToken owner = app.Begin (runnable)!;

        try
        {
            Task? dispatch = null;
            Assert.Null (OnWorker (() =>
                                 {
                                     app.Invoke (() => runnable.Text = "invoke");
                                     dispatch = app.InvokeAsync (owner, () => runnable.Title = "async");
                                 }));
            ((ApplicationImpl)app).Coordinator!.RunIteration ();
            Assert.True (dispatch!.IsCompletedSuccessfully);
            Assert.Equal ("invoke", runnable.Text);
            Assert.Equal ("async", runnable.Title);

            Assert.Null (OnWorker (() => dispatch = app.InvokeAsync (owner, () => runnable.Title = "stale")));
            app.End (owner);
            Assert.True (dispatch!.IsCanceled);
            Assert.Equal ("async", runnable.Title);
        }
        finally
        {
            app.End (owner);
        }
    }

    [Fact]
    public void WorkerEnd_DoesNotExemptUserLifecycleNotifications ()
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        SessionToken owner = app.Begin (runnable)!;
        runnable.IsRunningChanged += (_, _) => runnable.Title = "invalid notification";

        Assert.IsType<InvalidOperationException> (OnWorker (() => app.End (owner)));
        Assert.Null (owner.Runnable);
        Assert.False (runnable.IsRunning);
        Assert.NotEqual ("invalid notification", runnable.Title);
    }

    [Fact]
    public void WorkerEnd_RestoresOuterFocusOnUiIteration ()
    {
        using IApplication app = CreateApp ();
        using Runnable outer = new ();
        using Runnable inner = new ();
        SessionToken outerOwner = app.Begin (outer)!;
        SessionToken innerOwner = app.Begin (inner)!;

        try
        {
            Assert.Null (OnWorker (() => app.End (innerOwner)));
            Assert.False (inner.IsRunning);
            Assert.True (outer.IsRunning);
            ((ApplicationImpl)app).Coordinator!.RunIteration ();
            Assert.True (outer.HasFocus);
        }
        finally
        {
            app.End (innerOwner);
            app.End (outerOwner);
        }
    }

    [Fact]
    public void DeferredFocusRestoration_DoesNotFocusAnOuterSessionThatHasEnded ()
    {
        using IApplication app = CreateApp ();
        using Runnable outer = new ();
        using Runnable inner = new ();
        SessionToken outerOwner = app.Begin (outer)!;
        SessionToken innerOwner = app.Begin (inner)!;

        Assert.Null (OnWorker (() => app.End (innerOwner)));
        app.End (outerOwner);
        bool focusedBeforeDrain = outer.HasFocus;
        ((ApplicationImpl)app).DrainDispatches ();

        Assert.Equal (focusedBeforeDrain, outer.HasFocus);
        Assert.False (outer.IsModal);
        Assert.False (outer.IsRunning);
    }

    [Fact]
    public void WorkerDispose_CancelsPendingWorkAndCompletesCleanup ()
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        SessionToken owner = app.Begin (runnable)!;
        Task? pending = null;
        Assert.Null (OnWorker (() => pending = app.InvokeAsync (owner, () => runnable.Text = "must not run")));
        Assert.Null (OnWorker (app.Dispose));
        Assert.True (pending!.IsCanceled);
        Assert.False (app.Initialized);
        Assert.Null (app.MainThreadId);
        Assert.Null (owner.Runnable);
    }

    // Codex - GPT-6
    [Fact]
    public void ConcurrentDispose_WaitsForTheActiveTeardown ()
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        SessionToken token = app.Begin (runnable)!;
        using ManualResetEventSlim teardownEntered = new ();
        using ManualResetEventSlim finishTeardown = new ();
        using ManualResetEventSlim secondCallerStarted = new ();
        using ManualResetEventSlim secondCallerReturned = new ();
        TimeSpan timeout = TimeSpan.FromSeconds (10);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Exception? firstFailure = null;
        Exception? secondFailure = null;
        runnable.IsRunningChanging += (_, _) =>
                                      {
                                          teardownEntered.Set ();
                                          Assert.True (finishTeardown.Wait (timeout, cancellationToken));
                                      };
        Thread first = new (() => firstFailure = Record.Exception (app.Dispose))
        {
            IsBackground = true
        };
        Thread second = new (() =>
                             {
                                 secondFailure = Record.Exception (() =>
                                                                   {
                                                                       Assert.True (teardownEntered.Wait (timeout, cancellationToken));
                                                                       secondCallerStarted.Set ();
                                                                       app.Dispose ();
                                                                       Assert.False (app.Initialized);
                                                                       Assert.Null (app.Driver);
                                                                       Assert.Null (token.Runnable);
                                                                   });
                                 secondCallerReturned.Set ();
                             })
        {
            IsBackground = true
        };

        first.Start ();
        second.Start ();

        try
        {
            Assert.True (secondCallerStarted.Wait (timeout, cancellationToken));
            Assert.False (secondCallerReturned.Wait (TimeSpan.FromMilliseconds (100), cancellationToken));
            Assert.True (app.Initialized);
            Assert.NotNull (app.Driver);
        }
        finally
        {
            finishTeardown.Set ();
            Assert.True (first.Join (timeout));
            Assert.True (second.Join (timeout));
        }

        Assert.Null (firstFailure);
        Assert.Null (secondFailure);
    }

    // Codex - GPT-6
    [Fact]
    public void Dispose_ReentrantCallOnTheDisposingThreadReturns ()
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        SessionToken token = app.Begin (runnable)!;
        int notifications = 0;
        runnable.IsRunningChanging += (_, _) =>
                                      {
                                          app.Dispose ();
                                          notifications++;
                                      };

        Assert.Null (OnWorker (app.Dispose));
        Assert.Equal (1, notifications);
        Assert.False (app.Initialized);
        Assert.Null (app.Driver);
        Assert.Null (token.Runnable);
    }

    // Codex - GPT-6
    [Theory]
    [InlineData ("dispose")]
    [InlineData ("reentrant dispose")]
    [InlineData ("end")]
    public void End_PopoverQuitFailureStillNotifiesWhenDisposalRequiresCompletion (string operation)
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        SessionToken token = app.Begin (runnable)!;
        InvalidOperationException quitFailure = new ("Popover quit failed.");
        ApplicationPopover popovers = app.Popovers!;
        QuitCommandPopover popover = new (() =>
                                         {
                                             if (operation == "reentrant dispose")
                                             {
                                                 app.Dispose ();
                                             }

                                             throw quitFailure;
                                         });
        popovers.Register (popover);
        popovers.Show (popover);
        int notifications = 0;
        runnable.IsRunningChanging += (_, _) =>
                                      {
                                          runnable.Result = "saved";
                                          notifications++;
                                      };

        Action stop = operation == "dispose" ? app.Dispose : () => app.End (token);
        Assert.Same (quitFailure, Record.Exception (stop));

        if (operation == "end")
        {
            Assert.Equal (0, notifications);
            Assert.True (runnable.IsRunning);
            Assert.Same (runnable, token.Runnable);
            popovers.Hide (popover);
            app.End (token);
        }
        else
        {
            Assert.False (app.Initialized);
            Assert.Null (app.Driver);
        }

        Assert.Equal (1, notifications);
        Assert.Equal ("saved", token.Result);
        Assert.False (runnable.IsRunning);
        Assert.Null (token.Runnable);
    }

    [Theory]
    [InlineData ("changing")]
    [InlineData ("changed")]
    [InlineData ("modal")]
    public void WorkerDispose_WithInvalidNotification_StillReleasesEverySessionAndDriver (string notification)
    {
        using IApplication app = CreateApp ();
        using Runnable outer = new ();
        using Runnable inner = new ();
        SessionToken outerOwner = app.Begin (outer)!;
        SessionToken innerOwner = app.Begin (inner)!;

        switch (notification)
        {
            case "changing": inner.IsRunningChanging += (_, _) => inner.Title = "invalid"; break;
            case "changed": inner.IsRunningChanged += (_, _) => inner.Title = "invalid"; break;
            case "modal": inner.IsModalChanged += (_, _) => inner.Title = "invalid"; break;
        }

        Assert.IsType<InvalidOperationException> (OnWorker (app.Dispose));
        Assert.False (app.Initialized);
        Assert.Null (app.MainThreadId);
        Assert.Null (app.Driver);
        Assert.Empty (app.SessionStack!);
        Assert.Null (outerOwner.Runnable);
        Assert.Null (innerOwner.Runnable);
        Assert.False (outer.IsRunning);
        Assert.False (inner.IsRunning);
        Assert.Null (OnWorker (app.Dispose));
    }

    [Fact]
    public void DisposalOverridesStopVeto_AndRaisesFinalStateNotifications ()
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        SessionToken owner = app.Begin (runnable)!;
        var runningChanged = 0;
        var modalChanged = 0;
        runnable.IsRunningChanging += (_, args) => args.Cancel = true;
        runnable.IsRunningChanged += (_, _) => runningChanged++;
        runnable.IsModalChanged += (_, _) => modalChanged++;

        app.Dispose ();

        Assert.False (runnable.IsRunning);
        Assert.False (runnable.IsModal);
        Assert.Null (owner.Runnable);
        Assert.Equal (1, runningChanged);
        Assert.Equal (1, modalChanged);
    }

    // Codex - GPT-6
    [Theory]
    [InlineData ("allow")]
    [InlineData ("veto")]
    [InlineData ("throw")]
    public void DisposeDuringStopPreNotification_CompletesSessionOnce (string outcome)
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        SessionToken owner = app.Begin (runnable)!;
        var runningChanged = 0;
        var modalChanged = 0;
        InvalidOperationException failure = new ("stop notification");
        runnable.IsRunningChanging += (_, args) =>
                                      {
                                          app.Dispose ();
                                          args.Cancel = outcome == "veto";

                                          if (outcome == "throw")
                                          {
                                              throw failure;
                                          }
                                      };
        runnable.IsRunningChanged += (_, _) => runningChanged++;
        runnable.IsModalChanged += (_, _) => modalChanged++;

        Assert.Same (outcome == "throw" ? failure : null, Record.Exception (() => app.End (owner)));

        Assert.Equal (1, runningChanged);
        Assert.Equal (1, modalChanged);
        Assert.False (runnable.IsRunning);
        Assert.False (runnable.IsModal);
        Assert.Null (owner.Runnable);
        Assert.False (app.Initialized);
        Assert.Null (app.Driver);
    }

    // Codex - GPT-6
    [Fact]
    public void ResetDuringStopPreNotification_RaisesSessionEndedOnce ()
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        SessionToken owner = app.Begin (runnable)!;
        var sessionsEnded = 0;
        app.SessionEnded += (_, args) =>
                            {
                                Assert.Same (owner, args.State);
                                Assert.Null (owner.Runnable);
                                sessionsEnded++;
                            };
        runnable.IsRunningChanging += (_, args) =>
                                      {
                                          app.ResetState ();
                                          args.Cancel = true;
                                      };

        app.End (owner);

        Assert.Equal (1, sessionsEnded);
    }

    // Codex - GPT-6
    [Fact]
    public void EndAfterReinitialization_DoesNotCancelNewDispatch ()
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        using Runnable next = new ();
        SessionToken owner = app.Begin (runnable)!;
        Task? pending = null;
        var executed = false;
        runnable.IsRunningChanging += (_, args) =>
                                      {
                                          app.ResetState ();
                                          app.Init (DriverRegistry.Names.ANSI);
                                          Assert.Null (OnWorker (() => pending = app.InvokeAsync (() => executed = true)));
                                          args.Cancel = true;
                                      };

        app.End (owner);

        Assert.Null (owner.Runnable);
        Assert.False (pending!.IsCompleted);

        SessionToken nextToken = app.Begin (next)!;

        try
        {
            ((ApplicationImpl)app).DrainDispatches ();
            Assert.True (pending.IsCompletedSuccessfully);
            Assert.True (executed);
        }
        finally
        {
            app.End (nextToken);
        }
    }

    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void DeferredCleanupFailure_DoesNotPreventAnotherSessionTransition (bool begin)
    {
        using IApplication app = CreateApp ();
        using Runnable first = new ();
        using Runnable second = new ();
        SessionToken owner = app.Begin (first)!;
        InvalidOperationException failure = new ("earlier queued cleanup failed");
        var continued = false;
        Assert.Null (OnWorker (() =>
                             {
                                 app.End (owner);
                                 ApplicationImpl.RunLifecycleUiWork (app, () => throw failure);
                                 ApplicationImpl.RunLifecycleUiWork (app, () => continued = true);
                             }));

        if (!begin)
        {
            // Even End of an already-ended token must drain cleanup without throwing another session's error.
            app.End (owner);
            Assert.True (continued);
            Assert.Null (owner.Runnable);

            return;
        }

        SessionToken secondOwner = app.Begin (second)!;

        try
        {
            Assert.True (continued);
            Assert.True (second.IsRunning);
        }
        finally
        {
            app.End (secondOwner);
        }
    }

    [Fact]
    public void DeferredCleanupFailure_DoesNotPreventAnActiveSessionFromEnding ()
    {
        using IApplication app = CreateApp ();
        using Runnable outer = new ();
        using Runnable inner = new ();
        SessionToken outerOwner = app.Begin (outer)!;
        SessionToken innerOwner = app.Begin (inner)!;
        Assert.Null (OnWorker (() =>
                             {
                                 app.End (outerOwner);
                                 ApplicationImpl.RunLifecycleUiWork (app, () => throw new InvalidOperationException ("queued cleanup"));
                             }));

        app.End (innerOwner);

        Assert.False (inner.IsRunning);
        Assert.Null (innerOwner.Runnable);
    }

    [Fact]
    public void DeferredUngrab_DoesNotReleaseAReplacementGrab ()
    {
        using IApplication app = CreateApp ();
        using Runnable outer = new ();
        using Runnable inner = new ();
        View first = new ();
        View replacement = new ();
        outer.Add (first, replacement);
        SessionToken outerOwner = app.Begin (outer)!;
        SessionToken innerOwner = app.Begin (inner)!;

        try
        {
            app.Mouse.GrabMouse (first);
            Assert.Null (OnWorker (() => app.End (innerOwner)));
            app.Mouse.GrabMouse (replacement);
            ((ApplicationImpl)app).DrainDispatches ();
            Assert.True (app.Mouse.IsGrabbed (replacement));
        }
        finally
        {
            app.Mouse.UngrabMouse ();
            app.End (innerOwner);
            app.End (outerOwner);
        }
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (false, false)]
    [InlineData (true, false)]
    [InlineData (true, true)]
    public void End_ReleasesGrabsAcquiredDuringStopByTheEndingHierarchy (bool initialGrab, bool useAdornment)
    {
        using IApplication app = Application.Create ().Init (DriverRegistry.Names.DOTNET);
        using Runnable runnable = new ();
        View subView = new ();
        runnable.Add (subView);
        View grabView = useAdornment ? runnable.Border.GetOrCreateView () : subView;
        SessionToken token = app.Begin (runnable)!;

        if (initialGrab)
        {
            app.Mouse.GrabMouse (grabView);
        }

        // With no initial grab on the dotnet driver, this is the first use of Mouse.
        runnable.IsRunningChanging += (_, _) =>
                                      {
                                          app.Mouse.GrabMouse (grabView);
                                          Assert.True (app.Mouse.IsGrabbed (grabView));
                                      };

        app.End (token);

        Assert.False (app.Mouse.IsGrabbed ());
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void WorkerEnd_PreservesAGrabFromASessionStartedDuringModalNotification (bool restart)
    {
        using IApplication app = CreateApp ();
        using Runnable first = new ();
        using Runnable other = new ();
        Runnable next = restart ? first : other;
        SessionToken firstToken = app.Begin (first)!;
        using ManualResetEventSlim modalNotificationEntered = new ();
        using ManualResetEventSlim finishNotification = new ();
        TimeSpan timeout = TimeSpan.FromSeconds (10);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        Exception? failure = null;
        first.IsModalChanged += OnModalChanged;
        app.Mouse.GrabMouse (first);
        Thread worker = new (() => failure = Record.Exception (() => app.End (firstToken)))
        {
            IsBackground = true
        };
        worker.Start ();
        SessionToken? nextToken = null;

        try
        {
            Assert.True (modalNotificationEntered.Wait (timeout, cancellationToken));
            nextToken = app.Begin (next)!;
            app.Mouse.GrabMouse (next);
        }
        finally
        {
            finishNotification.Set ();
            Assert.True (worker.Join (timeout));
            first.IsModalChanged -= OnModalChanged;
        }

        try
        {
            Assert.Null (failure);
            ((ApplicationImpl)app).DrainDispatches ();
            Assert.True (app.Mouse.IsGrabbed (next));
        }
        finally
        {
            if (nextToken is not null)
            {
                app.End (nextToken);
            }
        }

        return;

        void OnModalChanged (object? _, EventArgs<bool> args)
        {
            if (args.Value)
            {
                return;
            }

            modalNotificationEntered.Set ();
            Assert.True (finishNotification.Wait (timeout, cancellationToken));
        }
    }

    // Codex - GPT-6
    [Fact]
    public void End_DoesNotUngrabMouseAcquiredInModalNotification ()
    {
        using IApplication app = CreateApp ();
        using Runnable first = new ();
        using Runnable replacement = new ();
        SessionToken firstToken = app.Begin (first)!;
        SessionToken? replacementToken = null;
        first.IsModalChanged += (_, _) =>
                                {
                                    replacementToken = app.Begin (replacement);
                                    app.Mouse.GrabMouse (replacement);
                                };

        try
        {
            app.Mouse.GrabMouse (first);
            app.End (firstToken);

            Assert.True (app.Mouse.IsGrabbed (replacement));
        }
        finally
        {
            if (replacementToken is not null)
            {
                app.End (replacementToken);
            }
        }
    }

    // Codex - GPT-6
    [Fact]
    public void End_DoesNotHidePopoverOpenedInStopNotification ()
    {
        using IApplication app = CreateApp ();
        using Runnable first = new ();
        using PopoverMenu popover = new ();
        SessionToken firstToken = app.Begin (first)!;
        ApplicationPopover popovers = app.Popovers!;
        popovers.Register (popover);
        first.IsRunningChanging += (_, _) => popovers.Show (popover);

        try
        {
            app.End (firstToken);

            Assert.Same (popover, popovers.GetActivePopover ());
            Assert.True (popover.Visible);
        }
        finally
        {
            popovers.DeRegister (popover);
        }
    }

    // Codex - GPT-6
    [Fact]
    public void WorkerEnd_DoesNotHideASecondPresentationOfTheSamePopover ()
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        using PopoverMenu popover = new ();
        SessionToken owner = app.Begin (runnable)!;
        ApplicationPopover popovers = app.Popovers!;
        popovers.Register (popover);
        popovers.Show (popover);

        try
        {
            Assert.Null (OnWorker (() => app.End (owner)));
            popovers.Hide (popover);
            popovers.Show (popover);
            ((ApplicationImpl)app).DrainDispatches ();

            Assert.Same (popover, popovers.GetActivePopover ());
            Assert.True (popover.Visible);
        }
        finally
        {
            popovers.DeRegister (popover);
        }
    }

    // Codex - GPT-6
    [Fact]
    public void End_DoesNotHideTheSamePopoverReopenedDuringQuit ()
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        using PopoverMenu popover = new ();
        SessionToken owner = app.Begin (runnable)!;
        ApplicationPopover popovers = app.Popovers!;
        popovers.Register (popover);
        popovers.Show (popover);
        popover.VisibleChanged += OnVisibleChanged;

        try
        {
            app.End (owner);

            Assert.Same (popover, popovers.GetActivePopover ());
            Assert.True (popover.Visible);
        }
        finally
        {
            popover.VisibleChanged -= OnVisibleChanged;
            popovers.DeRegister (popover);
        }

        return;

        void OnVisibleChanged (object? sender, EventArgs args)
        {
            if (!popover.Visible)
            {
                popover.VisibleChanged -= OnVisibleChanged;
                popovers.Show (popover);
            }
        }
    }

    // Codex - GPT-6
    [Fact]
    public void End_HidesAndClearsActiveNonViewPopover ()
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        SessionToken owner = app.Begin (runnable)!;
        Mock<IPopoverView> popover = new ();
        popover.SetupAllProperties ();
        ApplicationPopover popovers = app.Popovers!;
        popovers.Register (popover.Object);
        popovers.Show (popover.Object);

        app.End (owner);

        Assert.False (popover.Object.Visible);
        Assert.Null (popovers.GetActivePopover ());
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void End_DismissesTheModalSessionsPopoverDespiteQuitVeto (bool fromWorker)
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new ();
        using QuitCommandPopover popover = new (() => false);
        SessionToken owner = app.Begin (runnable)!;
        ApplicationPopover popovers = app.Popovers!;
        popovers.Register (popover);
        popovers.Show (popover);

        try
        {
            if (fromWorker)
            {
                Assert.Null (OnWorker (() => app.End (owner)));
                Assert.True (popover.Visible);
                ((ApplicationImpl)app).DrainDispatches ();
            }
            else
            {
                app.End (owner);
            }

            Assert.False (popover.Visible);
            Assert.Null (popovers.GetActivePopover ());
        }
        finally
        {
            popovers.DeRegister (popover);
        }
    }

    private sealed class QuitCommandPopover : PopoverImpl
    {
        public QuitCommandPopover (Func<bool?> quit) => AddCommand (Command.Quit, quit);
    }

    [Fact]
    public void ResetAndReinit_DoNotReplayOldLifecycleCleanup ()
    {
        using IApplication app = CreateApp ();
        using Runnable first = new ();
        SessionToken owner = app.Begin (first)!;
        Assert.Null (OnWorker (() => app.End (owner)));
        Assert.Null (OnWorker (() => app.ResetState ()));
        Assert.False (app.Initialized);
        Assert.Null (app.Driver);

        app.Init (DriverRegistry.Names.ANSI);
        using Runnable second = new ();
        SessionToken secondOwner = app.Begin (second)!;

        try
        {
            Assert.NotEqual (owner.Id, secondOwner.Id);
            app.Mouse.GrabMouse (second);
            ((ApplicationImpl)app).DrainDispatches ();
            Assert.True (app.Mouse.IsGrabbed (second));
            Assert.IsType<InvalidOperationException> (OnWorker (() => second.Title = "still enabled"));
        }
        finally
        {
            app.End (secondOwner);
        }
    }

    [Fact]
    public void NestedWindow_DiagnosticIdentifiesTheActualSession ()
    {
        using IApplication app = CreateApp ();
        using Runnable runnable = new () { Id = "session-owner" };
        Window nested = new () { Id = "non-session-window" };
        Label label = new ();
        nested.Add (label);
        runnable.Add (nested);
        SessionToken owner = app.Begin (runnable)!;

        try
        {
            InvalidOperationException error = Assert.IsType<InvalidOperationException> (OnWorker (() => label.Text = "invalid"));
            Assert.Contains ("runnable Runnable (Id='session-owner')", error.Message);
            Assert.Contains ("session " + owner.Id, error.Message);
        }
        finally
        {
            app.End (owner);
        }
    }

    [Fact]
    public void InheritedAssociationCache_TracksSwitchChangesRemovalAndReassociation ()
    {
        using IApplication first = Application.Create ().Init (DriverRegistry.Names.ANSI);
        using IApplication second = CreateApp ();
        using View root = new () { App = first };
        View subView = new ();
        View leaf = new ();
        root.Add (subView);
        subView.Add (leaf);

        Assert.Null (OnWorker (() => leaf.Title = "disabled"));
        first.EnableThreadAccessChecks ();
        Assert.IsType<InvalidOperationException> (OnWorker (() => leaf.Title = "enabled later"));
        root.App = second;
        first.EnableThreadAccessChecks (false);
        Assert.IsType<InvalidOperationException> (OnWorker (() => leaf.Title = "new owner"));
        root.Remove (subView);
        Assert.Null (OnWorker (() => leaf.Title = "detached"));
        subView.Dispose ();
    }

    [Fact]
    public void ExplicitApplicationInDeepSubtree_IsNotSkippedByAssociationValidation ()
    {
        Mock<IApplication> foreign = new ();
        foreign.As<IApplicationThreadAccess> ().SetupProperty (a => a.ThreadAccessChecksEnabled, true);
        foreign.SetupGet (a => a.MainThreadId).Returns (-1);
        using View root = new ();
        using View tree = new ();
        View branch = new ();
        View leaf = new () { App = foreign.Object };
        tree.Add (branch);
        branch.Add (leaf);
        foreign.SetupGet (a => a.Initialized).Returns (true);

        Assert.Throws<InvalidOperationException> (() => root.Add (tree));
        Assert.Empty (root.SubViews);
        Assert.Null (tree.SuperView);

        foreign.SetupGet (a => a.Initialized).Returns (false);
        branch.Remove (leaf);
        leaf.App = null;
        leaf.Dispose ();
        root.Add (tree);
        root.Remove (tree);
    }

    [Fact]
    public void CustomApplicationOwner_RefreshesAutomaticChecks ()
    {
        using IApplication app = CreateApp ();
        using AssociatedView view = new (app);
        Assert.IsType<InvalidOperationException> (OnWorker (() => view.Title = "custom owner"));
        view.ChangeOwner (null);
        Assert.Null (OnWorker (() => view.Title = "custom detached"));
    }

    // Codex - GPT-6
    [Fact]
    public void CustomApplicationOwner_VerifiesDestinationBeforeAssignment ()
    {
        using IApplication app = CreateApp ();
        using IApplication preInit = Application.Create ();
        using AssociatedView view = new (null);
        Assert.Null (OnWorker (() => view.ChangeOwner (preInit)));

        Assert.IsType<InvalidOperationException> (OnWorker (() => view.ChangeOwner (app)));

        Assert.Same (preInit, view.App);
        Assert.Null (OnWorker (() => view.Text = "still associated with pre-init owner"));
        view.ChangeOwner (app);
        Assert.IsType<InvalidOperationException> (OnWorker (() => view.Text = "denied"));
    }

    private sealed class AssociatedView : View
    {
        private IApplication? _owner;

        public AssociatedView (IApplication? owner) => ChangeOwner (owner);

        protected override IApplication? GetApp () => _owner;

        public void ChangeOwner (IApplication? owner)
        {
            VerifyAccess ();

            if (owner is { Initialized: true })
            {
                owner.VerifyAccess ();
            }

            _owner = owner;
            RefreshApplicationAssociation ();
        }
    }

    private static IApplication CreateApp () => Application.Create ().EnableThreadAccessChecks ().Init (DriverRegistry.Names.ANSI);

    private static Exception? OnWorker (Action action)
    {
        Exception? error = null;
        Thread worker = new (() => error = Record.Exception (action)) { IsBackground = true };
        worker.Start ();
        Assert.True (worker.Join (TimeSpan.FromSeconds (10)), "Worker failed to finish.");

        return error;
    }
}
