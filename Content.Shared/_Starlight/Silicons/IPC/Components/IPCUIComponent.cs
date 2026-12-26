namespace Content.Shared._Starlight.Silicons.IPC.Components;

[RegisterComponent]
public sealed partial class IPCUserInterfaceComponent : Component
{
    public TimeSpan NextUpdate = TimeSpan.Zero;

    public TimeSpan RefreshRate = TimeSpan.FromSeconds(5);
}
