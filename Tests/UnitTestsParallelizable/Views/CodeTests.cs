// Copilot

namespace ViewsTests;

public class CodeTests
{
    [Fact]
    public void EnableForDesign_Shows_All_Code_Roles ()
    {
        // Copilot
        Code code = new ();
        ((IDesignable)code).EnableForDesign ();

        Assert.NotNull (code.SyntaxHighlighter);
        Assert.NotNull (code.Language);

        code.SyntaxHighlighter!.ResetState ();
        HashSet<VisualRole> roles = [];

        foreach (string line in code.Text.ReplaceLineEndings ("\n").Split ('\n'))
        {
            foreach (StyledSegment segment in code.SyntaxHighlighter.Highlight (line, code.Language))
            {
                if (segment.Role is { } role)
                {
                    roles.Add (role);
                }
            }
        }

        foreach (VisualRole role in Enum.GetValues<VisualRole> ().Where (role => role >= VisualRole.Code))
        {
            Assert.Contains (role, roles);
        }
    }

    [Fact]
    public void Text_Set_Renders_Highlighted_Role ()
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        app.Driver!.SetScreenSize (10, 2);

        Attribute keywordAttr = new (Color.Blue, Color.Black, TextStyle.Bold);
        Scheme scheme = new ()
        {
            Normal = new Attribute (Color.White, Color.Black),
            CodeKeyword = keywordAttr
        };

        Code code = new ()
        {
            Width = Dim.Fill (),
            Height = Dim.Fill (),
            Language = "cs",
            SyntaxHighlighter = new RoleHighlighter (VisualRole.CodeKeyword),
            Text = "keyword"
        };
        code.SetScheme (scheme);

        using Runnable window = new () { Width = Dim.Fill (), Height = Dim.Fill (), BorderStyle = LineStyle.None };
        window.Add (code);

        app.Begin (window);
        app.LayoutAndDraw ();

        Cell [,]? contents = app.Driver.Contents;
        Assert.NotNull (contents);
        Assert.Equal (keywordAttr, contents! [0, 0].Attribute);
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (MouseFlags.WheeledDown, 5, 6)]
    [InlineData (MouseFlags.WheeledUp, 5, 4)]
    [InlineData (MouseFlags.WheeledRight, 6, 5)]
    [InlineData (MouseFlags.WheeledLeft, 4, 5)]
    public void MouseWheel_Over_Content_Scrolls_Viewport (MouseFlags flags, int expectedX, int expectedY)
    {
        using Code code = CreateScrollableCode ();
        code.Viewport = code.Viewport with { X = 5, Y = 5 };

        bool? handled = code.NewMouseEvent (new Mouse { Flags = flags, Position = new Point (1, 1) });

        Assert.True (handled);
        Assert.Equal (new Point (expectedX, expectedY), code.Viewport.Location);
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (MouseFlags.WheeledUp)]
    [InlineData (MouseFlags.WheeledLeft)]
    public void MouseWheel_At_Start_Does_Not_Scroll_Past_Content (MouseFlags flags)
    {
        using Code code = CreateScrollableCode ();

        code.NewMouseEvent (new Mouse { Flags = flags, Position = new Point (1, 1) });

        Assert.Equal (Point.Empty, code.Viewport.Location);
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (Command.Up, 5, 9)]
    [InlineData (Command.Down, 5, 11)]
    [InlineData (Command.Left, 4, 10)]
    [InlineData (Command.Right, 6, 10)]
    [InlineData (Command.PageUp, 5, 7)]
    [InlineData (Command.PageDown, 5, 13)]
    [InlineData (Command.LeftStart, 0, 10)]
    [InlineData (Command.RightEnd, int.MaxValue, 10)]
    [InlineData (Command.Start, 5, 0)]
    [InlineData (Command.End, 5, int.MaxValue)]
    public void Default_Key_Scrolls_Viewport (Command command, int expectedX, int expectedY)
    {
        using Code code = CreateScrollableCode ();
        code.Viewport = code.Viewport with { X = 5, Y = 10 };

        // The horizontal scroll bar takes one of the 5 rows, so a page (Viewport.Height - 1) is 3 rows
        Assert.Equal (4, code.Viewport.Height);

        // int.MaxValue means "scrolled as far as the content allows"
        int maxX = code.GetContentWidth () - code.Viewport.Width;
        int maxY = code.GetContentHeight () - code.Viewport.Height;
        Point expected = new (Math.Min (expectedX, maxX), Math.Min (expectedY, maxY));

        foreach (Key key in View.DefaultKeyBindings! [command].GetCurrentPlatformKeys ())
        {
            code.Viewport = code.Viewport with { X = 5, Y = 10 };

            Assert.True (code.NewKeyDownEvent (key));
            Assert.Equal (expected, code.Viewport.Location);
        }
    }

    private static Code CreateScrollableCode ()
    {
        Code code = new ()
        {
            Width = 10,
            Height = 5,
            Text = string.Join ('\n', Enumerable.Repeat (new string ('x', 40), 20))
        };
        code.BeginInit ();
        code.EndInit ();
        code.Layout ();

        return code;
    }

    private sealed class RoleHighlighter (VisualRole role) : ISyntaxHighlighter
    {
        public IReadOnlyList<StyledSegment> Highlight (string code, string? language) => [new (code, MarkdownStyleRole.CodeBlock, role: role)];

        public void ResetState () { }

        public string ThemeName => string.Empty;

        public Color? DefaultBackground => null;

        public Attribute? GetAttributeForScope (MarkdownStyleRole role) => null;
    }
}
