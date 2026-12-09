using System.Globalization;
using UICatalog.Scenarios;

namespace Scenarios;

public class TextFieldDirectionsTests
{
    // Codex - GPT-6
    [Theory]
    [InlineData (TextDirection.TopBottom_LeftRight, TextDirection.BottomTop_LeftRight)]
    [InlineData (TextDirection.TopBottom_RightLeft, TextDirection.BottomTop_RightLeft)]
    public void VerticalAutoDirection_ReordersMixedRunsAndRestoresManualChoice (TextDirection forward, TextDirection reverse)
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        app.Driver!.SetScreenSize (80, 25);
        using Window window = new ();
        TextFieldDirections.AddDirectionControls (app, window);
        app.Begin (window);

        CheckBox automatic = Assert.Single (window.SubViews.OfType<CheckBox> ());
        OptionSelector<TextDirection> selector = Assert.Single (window.SubViews.OfType<OptionSelector<TextDirection>> ());
        TextField field = Assert.Single (window.SubViews.OfType<TextField> ());
        field.Text = "AאבB";
        automatic.Value = CheckState.UnChecked;
        selector.Value = forward;
        AssertDrawing (forward, "AאבB");

        automatic.Value = CheckState.Checked;
        AssertDrawing (forward, "AבאB");
        automatic.Value = CheckState.UnChecked;
        AssertDrawing (forward, "AאבB");

        automatic.Value = CheckState.Checked;
        field.Text = "אבAB";
        AssertDrawing (reverse, "ABבא");
        automatic.Value = CheckState.UnChecked;
        AssertDrawing (forward, "אבAB");
        Assert.Equal ("אבAB", field.Text);

        void AssertDrawing (TextDirection direction, string expected)
        {
            app.LayoutAndDraw ();
            Assert.Equal (direction, field.TextDirection);
            Assert.Equal (direction, selector.Value);
            Rectangle viewport = field.ViewportToScreen ();
            int top = direction == reverse ? viewport.Bottom - expected.Length : viewport.Top;
            Cell [,] cells = app.Driver.Contents!;
            Assert.Equal (expected, string.Concat (Enumerable.Range (top, expected.Length).Select (row => cells [row, viewport.X].Grapheme)));
        }
    }

    // Codex - GPT-6
    [Theory]
    [InlineData (TextDirection.LeftRight_TopBottom, TextDirection.RightLeft_TopBottom)]
    [InlineData (TextDirection.LeftRight_BottomTop, TextDirection.RightLeft_BottomTop)]
    [InlineData (TextDirection.TopBottom_LeftRight, TextDirection.BottomTop_LeftRight)]
    [InlineData (TextDirection.TopBottom_RightLeft, TextDirection.BottomTop_RightLeft)]
    public void AutoDirection_PreservesOrientationAndUpdatesSelectedDirection (TextDirection forward, TextDirection reverse)
    {
        Func<CultureInfo?>? originalProvider = TextDirectionHelper.KeyboardLayoutCultureProvider;
        string layout = "00000409";
        TextDirectionHelper.KeyboardLayoutCultureProvider = () => TextDirectionHelper.ParseWindowsKeyboardLayoutCulture (layout);

        try
        {
            using IApplication app = Application.Create ();
            app.Init (DriverRegistry.Names.ANSI);
            app.Driver!.SetScreenSize (80, 25);
            using Window window = new ();
            TextFieldDirections.AddDirectionControls (app, window);
            app.Begin (window);

            CheckBox automatic = Assert.Single (window.SubViews.OfType<CheckBox> ());
            OptionSelector<TextDirection> selector = Assert.Single (window.SubViews.OfType<OptionSelector<TextDirection>> ());
            TextField field = Assert.Single (window.SubViews.OfType<TextField> ());
            bool vertical = TextFormatter.IsVerticalDirection (forward);

            automatic.Value = CheckState.UnChecked;
            selector.Value = reverse;
            automatic.Value = CheckState.Checked;
            Assert.False (selector.Enabled);
            AssertDirectionAndCell (forward, "A");

            field.Text = string.Empty;
            field.SetFocus ();
            Assert.True (field.NewKeyDownEvent (new Key ("א")));
            Assert.Equal ("א", field.Text);
            AssertDirectionAndCell (reverse, "א");

            field.Text = "123";
            AssertDirectionAndCell (forward, "1");
            layout = "00010401";
            AssertDirectionAndCell (reverse, "3");

            void AssertDirectionAndCell (TextDirection direction, string expectedEdge)
            {
                app.LayoutAndDraw ();
                Assert.Equal (direction, field.TextDirection);
                Assert.Equal (direction, selector.Value);
                Assert.Equal (vertical, field.Viewport.Height > 1);
                Rectangle viewport = field.ViewportToScreen ();
                int x = !vertical && direction == reverse ? viewport.Right - 1 : viewport.X;
                int y = vertical && direction == reverse ? viewport.Bottom - 1 : viewport.Y;
                Assert.Equal (expectedEdge, app.Driver.Contents! [y, x].Grapheme);
            }
        }
        finally
        {
            TextDirectionHelper.KeyboardLayoutCultureProvider = originalProvider;
        }
    }
}
