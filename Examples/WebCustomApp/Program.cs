using Terminal.Gui.App;
using Terminal.Gui.Views;

using IApplication app = Application.Create ().Init ("ansi");
app.Run<CounterWindow> ();
