// ReSharper disable CheckNamespace
using Content.Server.Lathe.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Emag.Systems;
using Content.Shared.Lathe;
using Robust.Shared.Timing;

namespace Content.Server.Lathe;

public sealed partial class LatheSystem
{
    private void FillProductionTiming(EntityUid uid, LatheComponent? component, LatheUpdateState state)
    {
        if (component?.CurrentRecipe == null)
            return;

        if (!TryComp<LatheProducingComponent>(uid, out var producing))
            return;

        state.ProductionStartTime = producing.StartTime;
        state.ProductionLength = producing.ProductionLength;
    }

    private void FillLubeStatus(EntityUid uid, LatheUpdateState state)
    {
        state.HasReagentSpeed = _reagentSpeed.HasReagentSpeed(uid);
        if (!state.HasReagentSpeed)
            return;

        if (_reagentSpeed.TryGetSpeedPreview(uid, out var factor, out var prints))
        {
            state.LubeActive = true;
            state.LubeFactor = factor;
            state.LubePrintsLeft = prints;
        }
    }

    private void OnSolutionChanged(Entity<LatheComponent> ent, ref SolutionChangedEvent args)
    {
        UpdateUserInterfaceState(ent.Owner, ent.Comp);
    }

    private void OnLatheEmagged(Entity<LatheComponent> ent, ref GotEmaggedEvent args)
    {
        if (!_uiSys.IsUiOpen(ent.Owner, LatheUiKey.Key))
            return;
        var lathe = ent.Owner;
        Timer.Spawn(TimeSpan.Zero, () =>
        {
            if (TerminatingOrDeleted(lathe))
                return;
            if (!_uiSys.IsUiOpen(lathe, LatheUiKey.Key))
                return;
            UpdateUserInterfaceState(lathe);
        });
    }
}
