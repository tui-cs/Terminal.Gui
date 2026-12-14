using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

internal sealed class CounterWindow : Window
{
    public CounterWindow ()
    {
        Title = "Session counter";
        int count = 0;
        Label total = new () { X = Pos.Center (), Y = Pos.Center () - 2, Text = "Count: 0" };
        Button increment = new () { X = Pos.Center (), Y = Pos.Center (), Text = "_Increment" };
        Button reset = new () { X = Pos.Center (), Y = Pos.Bottom (increment), Text = "_Reset" };

        increment.Accepted += (_, _) => total.Text = $"Count: {++count}";
        reset.Accepted += (_, _) =>
        {
            count = 0;
            total.Text = "Count: 0";
        };

        Add (total, increment, reset);
    }
}
