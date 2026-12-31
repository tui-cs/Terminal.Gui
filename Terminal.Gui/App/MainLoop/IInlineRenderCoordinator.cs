namespace Terminal.Gui.App;

internal interface IInlineRenderCoordinator
{
    bool IsRenderGateHeldByCurrentThread { get; }
    int InitialCursorRow { get; }
    void WithRenderGate (Action action);
}
