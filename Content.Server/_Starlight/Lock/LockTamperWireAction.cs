using Content.Server.Wires;
using Content.Server._Starlight.Lock.Components;
using Content.Server._Starlight.Lock.Systems;
using Content.Shared.Wires;

namespace Content.Server._Starlight.Lock;

public sealed partial class LockTamperWireAction : ComponentWireAction<LockTamperProtectionComponent>
{
    private LockTamperProtectionSystem _protection = default!;

    public override Color Color { get; set; } = Color.Orange;
    public override string Name { get; set; } = "wire-name-bomb-boom";
    public override object? StatusKey => null;

    public override StatusLightState? GetLightState(Wire wire, LockTamperProtectionComponent component) =>
        null;
    public override bool AddWire(Wire wire, int count) => count <= 2;

    public override void Initialize()
    {
        base.Initialize();
        _protection = EntityManager.System<LockTamperProtectionSystem>();
    }

    public override bool Cut(EntityUid user, Wire wire, LockTamperProtectionComponent component)
    {
        _protection.Detonate(wire.Owner, user);
        return true;
    }

    public override bool Mend(EntityUid user, Wire wire, LockTamperProtectionComponent component) =>
        true;

    public override void Pulse(EntityUid user, Wire wire, LockTamperProtectionComponent component) =>
        _protection.TryPulseDetonate(wire.Owner, user);
}
