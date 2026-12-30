using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Shared._Starlight.Blackstar;

// The action controller keeps targeting after the first click for these actions only.
[RegisterComponent, NetworkedComponent]
public sealed partial class BlackstarRunActionComponent : Component;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BlackstarRunComponent : Component
{
    [DataField(required: true)]
    public int Count;

    [DataField(required: true)]
    public float Spacing;

    [DataField(required: true)]
    public float Width;

    [DataField]
    public float Stagger;

    // Chosen once at acceptance. A null slot means no exposed face was available.
    [AutoNetworkedField]
    public Vector2?[]? BombOffsets;

    // Server cursor. Clients derive their own animation phase from the flight clock.
    public int Next;
    public int Completed;
}
