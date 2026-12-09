#nullable enable

namespace UICatalog.Scenarios;

[ScenarioMetadata ("Line Break Controls", "Compare wrapping with zero-width space (U+200B), word joiner (U+2060) and BOM (U+FEFF).")]
[ScenarioCategory ("Text and Formatting")]
[ScenarioCategory ("Unicode")]
[ScenarioCategory ("TableView")]
public sealed class LineBreakControls : Scenario
{
    public override void Main ()
    {
        using IApplication app = Application.Create ();
        app.Init ();

        using Window window = new ();
        window.Title = GetQuitKeyAndName ();
        window.CanFocus = true;

        Label widthLabel = new () { Text = "Columns" };
        NumericUpDown<int> width = new ();
        width.X = Pos.Right (widthLabel) + 1;
        width.Format = "{0,2}";
        width.Value = 10;
        Label instructions = new () { X = Pos.Right (width) + 2, Width = Dim.Fill (), Height = 1, Text = "-/+: width  1-3: tabs" };
        Tabs tabs = new () { Y = Pos.Bottom (width), Width = Dim.Fill (), Height = Dim.Fill () };
        window.Add (widthLabel, width, instructions, tabs);

        TableView zeroWidthSpace = AddTable ("1 U+200B");
        TableView wordJoiner = AddTable ("2 U+2060");
        TableView legacyNoBreakSpace = AddTable ("3 U+FEFF");

        zeroWidthSpace.KeyDown += HandleKey;
        wordJoiner.KeyDown += HandleKey;
        legacyNoBreakSpace.KeyDown += HandleKey;
        tabs.KeyDown += HandleKey;
        window.KeyDown += HandleKey;
        width.ValueChanging += (_, e) => e.Handled = e.NewValue is < 1 or > 40;
        width.ValueChanged += (_, _) => UpdateTables ();
        UpdateTables ();

        app.Run (window);

        void HandleKey (object? _, Key key)
        {
            TableView? table = key.KeyCode switch
            {
                KeyCode.D1 => zeroWidthSpace,
                KeyCode.D2 => wordJoiner,
                KeyCode.D3 => legacyNoBreakSpace,
                _ => null
            };

            if (table is { })
            {
                tabs.Value = table;
                key.Handled = true;

                return;
            }

            int direction = key.AsRune.Value switch
            {
                '-' => -1,
                '+' => 1,
                _ => 0
            };

            if (direction == 0)
            {
                return;
            }

            width.Value += direction;
            key.Handled = true;
        }

        TableView AddTable (string title)
        {
            TableView table = new ();
            table.Title = title;
            table.FullRowSelect = true;
            table.Style.AlwaysShowHeaders = true;
            table.Style.ShowHorizontalHeaderOverline = false;
            table.Style.ShowHorizontalHeaderUnderline = false;
            tabs.Add (table);

            return table;
        }

        void UpdateTables ()
        {
            SetRows (zeroWidthSpace,
                     ("Plain text", "softwrapping"),
                     ("Zero-width space", "soft\u200Bwrapping"),
                     ("URL with break points", "https://\u200Bexample.io\u200B/docs/\u200Bquickstart"),
                     ("Break after hyphen", "use re-\u200Bentry"),
                     ("Plain emoji", "ready 🍎👩‍👧B"),
                     ("Emoji with U+200B", "ready 🍎\u200B👩‍👧B"));
            SetRows (wordJoiner,
                     ("Ordinary spaces", "red blue green"),
                     ("Joiner before green", "red blue \u2060green"),
                     ("Plain hyphen", "use re-entry"),
                     ("Joiner after hyphen", "use re-\u2060entry"),
                     ("Emoji with plain hyphen", "ready 🍎-👩‍👧B"),
                     ("Emoji with U+2060", "ready 🍎-\u2060👩‍👧B"));
            SetRows (legacyNoBreakSpace,
                     ("Plain hyphen", "use re-entry"),
                     ("Word joiner (U+2060)", "use re-\u2060entry"),
                     ("Legacy no-break space", "use re-\uFEFFentry"),
                     ("Emoji with plain hyphen", "ready 🍎-👩‍👧B"),
                     ("Emoji with U+FEFF", "ready 🍎-\uFEFF👩‍👧B"));
        }

        void SetRows (TableView table, params (string Name, string Text) [] samples)
        {
            List<(string Sample, string Line)> rows = [];

            foreach ((string name, string text) in samples)
            {
                List<string> lines = TextFormatter.Format (text, width.Value, justify: false, wordWrap: true);

                for (int line = 0; line < lines.Count; line++)
                {
                    rows.Add ((line == 0 ? name : string.Empty, lines [line]));
                }
            }

            table.Style.GetOrCreateColumnStyle (0).MinWidth = samples.Max (sample => sample.Name.Length);
            table.Table = new EnumerableTableSource<(string Sample, string Line)> (
                rows,
                new () { ["Sample"] = row => row.Sample, ["Wrapped line"] = row => row.Line });
        }
    }
}
