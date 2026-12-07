namespace UICatalog.Scenarios;

[ScenarioMetadata ("TextField Directions", "Edit mixed-direction text in all eight TextField directions.")]
[ScenarioCategory ("Text and Formatting")]
public class TextFieldDirections : Scenario
{
    public override void Main ()
    {
        using IApplication app = Application.Create ();
        app.Init ();

        using Window window = new ();
        window.Title = GetQuitKeyAndName ();
        AddDirectionControls (app, window);
        app.Run (window);
    }

    internal static void AddDirectionControls (IApplication app, Window window)
    {
        Label instructions = new () { Text = "Press Tab to move between controls and the text field." };
        window.Add (instructions);

        CheckBox automaticDirection = new ()
        {
            Title = "_Auto direction",
            Y = Pos.Bottom (instructions) + 1,
            Value = CheckState.Checked
        };
        window.Add (automaticDirection);

        OptionSelector<TextDirection> directions = new ()
        {
            Title = "Text direction",
            Y = Pos.Bottom (automaticDirection),
            BorderStyle = LineStyle.Single,
            AssignHotKeys = false,
            Value = TextDirection.LeftRight_TopBottom
        };
        window.Add (directions);

        NumericUpDown<int> width = new ()
        {
            Title = "Field width",
            Y = Pos.Bottom (directions) + 1,
            Width = 16,
            BorderStyle = LineStyle.Single,
            Value = 24
        };
        window.Add (width);

        TextField field = new ()
        {
            X = Pos.Right (directions) + 1,
            Y = Pos.Top (directions),
            Width = width.Value,
            BorderStyle = LineStyle.Single,
            Text = "ABC אבג 123 😀 👩‍💻"
            // Text = "אבג ABC 123 😀 👩‍💻"
            // Text = "ABC 123 😀 👩‍💻 אבג"
        };
        window.Add (field);

        // Keep room for the border and one content cell at the minimum width.
        width.ValueChanging += (_, args) => args.Handled = args.NewValue < 3;
        width.ValueChanged += (_, args) => field.Width = args.NewValue;

        TextDirection manualDirection = TextDirection.LeftRight_TopBottom;
        directions.ValueChanged += (_, args) =>
        {
            if (automaticDirection.Value != CheckState.Checked && args.Value is { } direction)
            {
                manualDirection = direction;
                field.TextDirection = direction;
                UpdateFieldHeight ();
            }
        };

        automaticDirection.ValueChanged += (_, args) =>
        {
            directions.Enabled = args.NewValue != CheckState.Checked;

            if (args.NewValue == CheckState.Checked)
            {
                field.UseAutomaticTextDirection ();
                UpdateFieldHeight ();
                SyncAutomaticSelection ();

                return;
            }

            if (directions.Value != manualDirection)
            {
                directions.Value = manualDirection;

                return;
            }

            field.TextDirection = manualDirection;
            UpdateFieldHeight ();
        };

        field.TextChanged += (_, _) => SyncAutomaticSelection ();
        app.LayoutAndDrawComplete += (_, _) => SyncAutomaticSelection ();
        directions.Enabled = false;
        UpdateFieldHeight ();
        SyncAutomaticSelection ();

        void SyncAutomaticSelection ()
        {
            if (automaticDirection.Value == CheckState.Checked && directions.Value != field.TextDirection)
            {
                directions.Value = field.TextDirection;
            }
        }

        void UpdateFieldHeight ()
        {
            bool vertical = TextFormatter.IsVerticalDirection (field.TextDirection);
            field.Height = vertical ? Dim.Fill () : 3;
        }
    }
}
