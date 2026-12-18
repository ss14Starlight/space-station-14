using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Vespuli;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VespuliTraceComponent : Component
{
    [DataField]
    public SoundSpecifier TriggerSound = new SoundPathSpecifier("/Audio/_Starlight/Voice/Vespuli/vespuli_exclaim.ogg");

    [DataField]
    [AutoNetworkedField]
    public string Phrase = string.Empty;

    [AutoNetworkedField]
    public EntityUid? OwnerUid;

    [AutoNetworkedField]
    public string OwnerName = string.Empty;
}
