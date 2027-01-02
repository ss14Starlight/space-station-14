using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Enums;

namespace Content.Shared._Starlight.Xenobiology.Potions;

public sealed partial class SlimeGenderChangePotionSystem : EntitySystem
{
    [Dependency] private EntityManager _entityManager = default!;
    [Dependency] private SharedHumanoidAppearanceSystem _sharedHumanoidAppearanceSystem = default!;
    [Dependency] private SharedPopupSystem _sharedPopupSystem = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlimeGenderChangePotionComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<SlimeGenderChangePotionComponent, GetVerbsEvent<InteractionVerb>>(OnGetVerbs);
    }

    private void OnAfterInteract(Entity<SlimeGenderChangePotionComponent> ent, ref AfterInteractEvent args)
    {
        if (!args.Target.HasValue || !args.CanReach) return;
        args.Handled = true;
        if (!_entityManager.TryGetComponent<HumanoidAppearanceComponent>(args.Target.Value,
                out var humanoidAppearanceComponent)) return;
        if (!ent.Comp.Gender.HasValue)
        {
            _sharedPopupSystem.PopupPredicted(Loc.GetString("slime-gender-select-first"), args.User, args.User);
            return;
        }

        if (ent.Comp.Gender.Value == humanoidAppearanceComponent.Gender)
        {
            _sharedPopupSystem.PopupPredicted(Loc.GetString($"comp-gender-change-potion-{ent.Comp.Gender.Value.ToString().ToLowerInvariant()}-set-already"), args.User, args.User);
            return;
        }
        _sharedHumanoidAppearanceSystem.SetGender((args.Target.Value, humanoidAppearanceComponent), ent.Comp.Gender.Value);
        _sharedPopupSystem.PopupPredicted(Loc.GetString($"comp-gender-change-potion-{ent.Comp.Gender.Value.ToString().ToLowerInvariant()}-set"), args.User, args.User);
        PredictedQueueDel(args.Used);
    }

    private void OnGetVerbs(Entity<SlimeGenderChangePotionComponent> entity, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        var setGenderCategory = new VerbCategory(Loc.GetString("comp-gender-change-potion-category"), null, false);

        foreach (var gender in new[] { Gender.Neuter, Gender.Epicene, Gender.Female, Gender.Male })
        {
            var key = $"comp-gender-change-potion-{gender.ToString().ToLowerInvariant()}";
            var selected = entity.Comp.Gender == gender;

            args.Verbs.Add(new InteractionVerb
            {
                Text = Loc.GetString(key),
                Act = () => entity.Comp.Gender = gender,
                Disabled = selected,
                Selected = selected,
                Message = Loc.GetString(selected ? $"{key}-set-already" : $"{key}-set"),
                Category = setGenderCategory,
            });
        }
    }
}
