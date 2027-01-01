namespace Terminal.Gui.App;

/// <summary>Identifies callers that must release the render gate before application teardown can finish.</summary>
internal interface IRenderGateOwner
{
    bool IsRenderGateHeldByCurrentThread { get; }
}
