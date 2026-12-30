using Robust.Shared.Audio;
using Robust.Shared.Network;

namespace Content.Shared._Starlight.Vespuli;

[RegisterComponent]
public sealed partial class VespuliTraceComponent : Component
{
    /// <summary>
    /// The sound played after a valid tripper triggers the trace and its phrase is delivered.
    /// </summary>
    [DataField]
    public SoundSpecifier TriggerSound = new SoundPathSpecifier("/Audio/_Starlight/Voice/Vespuli/vespuli_exclaim.ogg");

    public string Phrase = string.Empty;

    public EntityUid? OwnerUid;

    public NetUserId? OwnerUserId;

    public string OwnerName = string.Empty;
}
