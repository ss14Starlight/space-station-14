using Content.Shared._Starlight.Antags.BloodBound.Components;
using Content.Shared._Starlight.Language;
using Content.Shared._Starlight.Language.Events;
using Content.Shared.Actions;
using Content.Shared.Antag;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Starlight.Antags.BloodBound.Systems;

public abstract partial class SharedBloodBoundSystem : EntitySystem
{
    [Dependency] protected SharedActionsSystem Actions = default!;

    private static readonly ProtoId<LanguagePrototype> _darktongue = "Darktongue";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BloodBoundComponent, ComponentGetStateAttemptEvent>(OnAttemptGetState);
        SubscribeLocalEvent<BloodBoundComponent, DetermineEntityLanguagesEvent>(OnDetermineLanguages);
    }

    private void OnDetermineLanguages(Entity<BloodBoundComponent> entity, ref DetermineEntityLanguagesEvent args)
    {
        if (entity.Comp.LifeStage >= ComponentLifeStage.Stopping)
            return;

        args.SpokenLanguages.Add(_darktongue);
        args.UnderstoodLanguages.Add(_darktongue);
    }

    private void OnAttemptGetState(Entity<BloodBoundComponent> entity, ref ComponentGetStateAttemptEvent args)
    {
        if (args.Player?.AttachedEntity is not {} uid)
            return;

        args.Cancelled = !HasComp<BloodBoundComponent>(uid) && !HasComp<ShowAntagIconsComponent>(uid);
    }

    /// <summary>
    /// Clears the current partner and grants the Convert action so this Blood Bound can recruit a new partner.
    /// </summary>
    public void BeginRecruitment(Entity<BloodBoundComponent?> entity)
    {
        if (!Resolve(entity, ref entity.Comp))
            return;

        entity.Comp.Partner = null;
        entity.Comp.CanRecruit = true;
        Actions.AddAction(entity, ref entity.Comp.ConvertActionEntity, entity.Comp.ConvertAction);
        Dirty(entity.Owner, entity.Comp);

        var ev = new BloodBoundRecruitmentStartedEvent();
        RaiseLocalEvent(entity.Owner, ref ev);
    }
}

/// <summary>
/// Raised on a Blood Bound when they become able to recruit a partner.
/// </summary>
[ByRefEvent]
public readonly record struct BloodBoundRecruitmentStartedEvent;
