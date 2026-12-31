// Claude Code - claude-opus-5-6

using System.Data;

namespace ViewsTests;

/// <summary>Tests that <see cref="TableView"/> and <see cref="TreeView"/> draw right-to-left text in display order.</summary>
public class RightToLeftTableAndTreeTests
{
    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData ("אבג", "גבא")]
    [InlineData ("אבג 12", "12 גבא")]
    [InlineData ("Log אבג ok", "Log גבא ok")]
    [InlineData ("Log ok", "Log ok")]
    public void TableCell_DrawsInVisualOrder (string text, string expected)
    {
        using TableView table = CreateTable ("Col", text);

        Assert.Equal (["Col", expected], Draw (table, 20, 2));
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void TableHeader_DrawsInVisualOrder ()
    {
        using TableView table = CreateTable ("אבג 12", "ok");

        Assert.Equal (["12 גבא", "ok"], Draw (table, 20, 2));
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (Alignment.Start, "גבא")]
    [InlineData (Alignment.Center, "   גבא")]
    [InlineData (Alignment.End, "       גבא")]
    public void TableCell_KeepsColumnAlignment (Alignment alignment, string expected)
    {
        using TableView table = CreateTable ("Col", "אבג");
        table.Style.ColumnStyles.Add (0, new ColumnStyle { Alignment = alignment });

        Assert.Equal (expected, Draw (table, 10, 2) [1]);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void TableColumns_StayInPlace ()
    {
        using DataTable data = new ();
        data.Columns.Add ("אב");
        data.Columns.Add ("גד");
        data.Rows.Add ("הו", "זח");
        using TableView table = CreateTable (new DataTableSource (data));

        Assert.Equal (["בא דג", "וה חז"], Draw (table, 20, 2));
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData ("אבגדהו", "…דגבא")]
    [InlineData ("ab גדהו", "ab ג…")]
    [InlineData ("abcdef", "abcd…")]
    public void TruncatedTableCell_LosesTheEndOfItsText (string text, string expected)
    {
        using TableView table = CreateTable ("C", text);
        table.Style.ColumnStyles.Add (0, new ColumnStyle { MaxWidth = 4 });

        Assert.Equal (expected, Draw (table, 5, 2) [1]);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void PrimaryTableCell_InvertsTheWholeFirstGrapheme ()
    {
        // The last letter has a combining mark, and it is drawn first.
        using TableView table = CreateTable ("Col", "אב\u05BC");
        table.Style.InvertSelectedCellFirstCharacter = true;

        Assert.Equal ("ב\u05BCא", Draw (table, 20, 2) [1]);
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void TreeTable_KeepsTreeLinesOnTheLeft (bool withCheckBoxes)
    {
        using TableView table = new ();
        TreeNode root = CreateNodes ();
        TreeView<ITreeNode> tree = new () { TreeBuilder = new TreeNodeBuilder (), AspectGetter = node => node.Text };
        tree.AddObject (root);
        tree.ExpandAll ();

        using TreeTableSource<ITreeNode> source = new (table, "Name", tree, []);
        ApplyStyle (table);
        table.Table = withCheckBoxes ? new CheckBoxTableSourceWrapperByIndex (table, source) : source;

        string check = withCheckBoxes ? $"{Glyphs.CheckStateUnChecked} " : "";

        string [] expected =
        [
            $"{check}{Glyphs.LLCorner}{Glyphs.Collapse}12 גבא",
            $"{check}  {Glyphs.LeftTee}{Glyphs.HLine}דה",
            $"{check}  {Glyphs.LLCorner}{Glyphs.HLine}ok"
        ];

        Assert.Equal (expected, Draw (table, 20, 4) [1..]);
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (1, "└…")]
    [InlineData (3, "└-…א")]
    [InlineData (5, "└-…גבא")]
    public void TruncatedTreeTableCell_KeepsTreeLinesOnTheLeft (int maxWidth, string expected)
    {
        using TableView table = new ();
        TreeView<ITreeNode> tree = new () { TreeBuilder = new TreeNodeBuilder (), AspectGetter = node => node.Text };
        tree.AddObject (CreateNodes ());
        tree.ExpandAll ();

        using TreeTableSource<ITreeNode> source = new (table, "N", tree, []);
        ApplyStyle (table);
        table.Table = source;
        table.Style.ColumnStyles.Add (0, new ColumnStyle { MaxWidth = maxWidth });

        Assert.Equal (expected, Draw (table, maxWidth + 1, 2) [1]);
    }

    // Claude Code - claude-opus-5-6
    [Theory]
    [InlineData (false)]
    [InlineData (true)]
    public void TreeNodes_DrawInVisualOrder_AfterTheTreeLines (bool withCheckBoxes)
    {
        using TreeView tree = new ();
        tree.CheckboxMode = withCheckBoxes;
        tree.AddObject (CreateNodes ());
        tree.ExpandAll ();

        string check = withCheckBoxes ? $"{Glyphs.CheckStateUnChecked} " : "";

        string [] expected =
        [
            $"{Glyphs.LLCorner}{Glyphs.Collapse}{check}12 גבא",
            $"  {Glyphs.LeftTee}{Glyphs.HLine}{check}דה",
            $"  {Glyphs.LLCorner}{Glyphs.HLine}{check}ok"
        ];

        Assert.Equal (expected, Draw (tree, 20, 3));
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void WideTreeNode_ScrollsHorizontallyInVisualOrder ()
    {
        using TreeView tree = new ();
        tree.AddObject (new TreeNode { Text = "אבגדה" });

        Assert.Equal ("└─הדג", Draw (tree, 5, 2) [0]);
        Assert.Equal ("הדגבא", Draw (tree, 5, 2, () => tree.Viewport = tree.Viewport with { X = 2 }) [0]);
    }

    // Claude Code - claude-opus-5-6
    [Fact]
    public void DrawLine_ReceivesNodeTextInVisualOrder ()
    {
        using TreeView tree = new ();
        tree.AddObject (new TreeNode { Text = "אבג" });
        string? modelText = null;
        tree.DrawLine += (_, e) => modelText = string.Concat (e.Cells.Skip (e.IndexOfModelText).Select (cell => cell.Grapheme)).TrimEnd ();

        Draw (tree, 10, 1);

        Assert.Equal ("גבא", modelText);
    }

    private static TreeNode CreateNodes () =>
        new () { Text = "אבג 12", Children = [new TreeNode { Text = "הד" }, new TreeNode { Text = "ok" }] };

    private static TableView CreateTable (string header, string cell)
    {
        DataTable data = new ();
        data.Columns.Add (header);
        data.Rows.Add (cell);

        return CreateTable (new DataTableSource (data));
    }

    private static TableView CreateTable (ITableSource source)
    {
        TableView table = new ();
        ApplyStyle (table);
        table.Table = source;

        return table;
    }

    private static void ApplyStyle (TableView table)
    {
        table.Style.ShowHorizontalHeaderOverline = false;
        table.Style.ShowHorizontalHeaderUnderline = false;
        table.Style.ShowVerticalCellLines = false;
        table.Style.ShowVerticalHeaderLines = false;
        table.Style.ShowHorizontalBottomLine = false;
    }

    private static string [] Draw (View view, int width, int height, Action? change = null)
    {
        using IApplication app = Application.Create ();
        app.Init (DriverRegistry.Names.ANSI);
        app.Driver!.SetScreenSize (width, height);

        using Runnable runnable = new ();
        view.Width = Dim.Fill ();
        view.Height = Dim.Fill ();
        runnable.Add (view);
        app.Begin (runnable);
        change?.Invoke ();
        app.LayoutAndDraw ();
        string [] lines = [.. app.Driver.ToString ()!.Split ('\n').Take (height).Select (line => line.TrimEnd ())];
        runnable.Remove (view);

        return lines;
    }
}
