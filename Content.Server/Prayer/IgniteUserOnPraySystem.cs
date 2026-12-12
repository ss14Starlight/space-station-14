using Content.Server.Atmos.EntitySystems;
using Content.Server.Prayer.Components;
using Content.Shared.Atmos.Components;

// Begin Starlight
namespace Content.Server.Prayer;

public sealed partial class IgniteUserOnPraySystem : EntitySystem
{
    [Dependency] private FlammableSystem _flammable = default!;

    [SubscribeLocalEvent]
    private void OnPrayerPerformed(Entity<IgniteUserOnPrayComponent> ent, ref PrayerPerformedEvent args) // Implementation of the IgniteUserOnPrayComponent. When the user prays using an entity with this component, they will be ignited with X stacks.
    {
        if (!TryComp<FlammableComponent>(args.User, out var flammable))
            return;

        _flammable.AdjustFireStacks(args.User, ent.Comp.FireStacks, flammable, ignite: true);
    }
}
// End Starlight
