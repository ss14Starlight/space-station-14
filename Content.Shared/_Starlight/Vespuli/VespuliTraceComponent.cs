using Robust.Shared.Audio;
using Robust.Shared.Network;

namespace Content.Shared._Starlight.Vespuli;

[RegisterComponent]
public sealed partial class VespuliTraceComponent : Component
{
    [DataField]
    public SoundSpecifier TriggerSound = new SoundPathSpecifier("/Audio/_Starlight/Voice/Vespuli/vespuli_exclaim.ogg");

    public string Phrase = string.Empty;

    public EntityUid? OwnerUid;

    public NetUserId? OwnerUserId;

    public string OwnerName = string.Empty;
}
