using Robust.Shared.GameStates;

// ReSharper disable CheckNamespace
namespace Content.Shared._Starlight.Medical.Cpr;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CprSessionComponent : Component
{
    [DataField, AutoNetworkedField] public NetEntity Target = NetEntity.Invalid;
}
