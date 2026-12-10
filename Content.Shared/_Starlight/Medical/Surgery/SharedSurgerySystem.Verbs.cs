using System.Linq;
using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.Medical.Surgery.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Interaction;
using Content.Shared.Verbs;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.Medical.Surgery;

public abstract partial class SharedSurgerySystem
{
    [Dependency] private SharedUserInterfaceSystem _sharedUi = default!;

    private readonly List<SurgeryToolUse> _surgeryToolUses = [];

    private sealed record SurgeryToolUse(
        bool HasSpeciesCondition,
        HashSet<ProtoId<SpeciesPrototype>> Whitelist,
        HashSet<ProtoId<SpeciesPrototype>> Blacklist,
        HashSet<Type> RequiredTools);

    private void InitializeVerbs()
    {
        SubscribeLocalEvent<SurgeryTargetComponent, GetVerbsEvent<InteractionVerb>>(AddSurgeryVerb);
        SubscribeLocalEvent<SurgeryToolComponent, AfterInteractEvent>(OnStandInHintAfterInteract);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnVerbsPrototypesReloaded);
        RebuildSurgeryToolCache();
        RebuildBoneGelSubstituteRegistry();
    }

    private void OnVerbsPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (!args.WasModified<EntityPrototype>())
            return;

        RebuildSurgeryToolCache();
        RebuildBoneGelSubstituteRegistry();
        OnSurgeryPrototypesReloaded();
    }

    protected virtual void OnSurgeryPrototypesReloaded()
    {
    }

    private void RebuildSurgeryToolCache()
    {
        _surgeryToolUses.Clear();

        foreach (var proto in ProtoMan.EnumeratePrototypes<EntityPrototype>())
        {
            if (!proto.TryComp<SurgeryComponent>(out var surgery, _compFactory))
                continue;

            var tools = new HashSet<Type>();
            foreach (var stepId in surgery.Steps)
            {
                if (!ProtoMan.TryIndex<EntityPrototype>(stepId, out var stepProto)
                    || !stepProto.TryComp<SurgeryStepComponent>(out var step, _compFactory)
                    || step.Tools == null)
                    continue;

                foreach (var reg in step.Tools.Values)
                    tools.Add(reg.Component.GetType());
            }

            if (tools.Count == 0)
                continue;

            var whitelist = new HashSet<ProtoId<SpeciesPrototype>>();
            var blacklist = new HashSet<ProtoId<SpeciesPrototype>>();
            var hasCondition = proto.TryComp<SurgerySpeciesConditionComponent>(out var speciesCond, _compFactory);
            if (hasCondition)
            {
                whitelist.UnionWith(speciesCond!.SpeciesWhitelist);
                blacklist.UnionWith(speciesCond.SpeciesBlacklist);
            }

            _surgeryToolUses.Add(new SurgeryToolUse(hasCondition, whitelist, blacklist, tools));
        }
    }

    private void AddSurgeryVerb(Entity<SurgeryTargetComponent> target, ref GetVerbsEvent<InteractionVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.User == target.Owner)
            return;

        if (!TryComp<HandsComponent>(args.User, out var hands))
            return;

        var user = args.User;
        var targetUid = target.Owner;
        foreach (var held in _hands.EnumerateHeld((args.User, hands)))
        {
            if (!CanToolOperateOn(held, targetUid))
                continue;

            InteractionVerb verb = new()
            {
                Act = () => OpenSurgeryUi(user, targetUid),
                Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/_Starlight/Interface/VerbIcons/scalpel.svg.192dpi.png")),
                Text = Loc.GetString("surgery-verb-perform"),
                Priority = -1,
                TextStyleClass = ActivationVerb.DefaultTextStyleClass,
            };
            args.Verbs.Add(verb);
            return;
        }
    }

    private bool CanToolOperateOn(EntityUid tool, EntityUid target)
    {
        var species = CompOrNull<HumanoidAppearanceComponent>(target)?.Species;

        foreach (var toolComp in AllComps(tool).OfType<ISurgeryToolComponent>())
        {
            var toolType = toolComp.GetType();
            foreach (var entry in _surgeryToolUses)
            {
                if (species == null)
                {
                    if (entry.HasSpeciesCondition)
                        continue;
                }
                else
                {
                    if (!entry.HasSpeciesCondition)
                        continue;

                    if (entry.Whitelist.Count > 0 && !entry.Whitelist.Contains(species.Value))
                        continue;

                    if (entry.Blacklist.Contains(species.Value))
                        continue;
                }

                if (entry.RequiredTools.Contains(toolType))
                    return true;
            }
        }

        return false;
    }

    public bool IsStandInOnlyTool(EntityUid tool)
        => IsStandInOnly(AllComps(tool).OfType<ISurgeryToolComponent>());

    private static bool IsStandInOnly(IEnumerable<ISurgeryToolComponent> comps)
        => comps.Any() && comps.All(t => t.SuccessRate < 1f);

    private void OnStandInHintAfterInteract(Entity<SurgeryToolComponent> ent, ref AfterInteractEvent args)
    {
        if (!_net.IsClient)
            return;

        var user = args.User;
        if (args.Handled
            || !args.CanReach
            || args.Target == null
            || !HasComp<SurgeryTargetComponent>(args.Target)
            || user == args.Target)
            return;

        if (_cfg.GetCVar(StarlightCCVars.SurgeryAltOpenHintSeen))
            return;

        if (!IsStandInOnlyTool(ent.Owner))
            return;

        _cfg.SetCVar(StarlightCCVars.SurgeryAltOpenHintSeen, true);
        _cfg.SaveToFile();
        RaiseNetworkEvent(new RequestSurgeryAltOpenHint(GetNetEntity(ent.Owner)));
    }

    private void OpenSurgeryUi(EntityUid user, EntityUid target)
    {
        if (user == target || !HasComp<SurgeryTargetComponent>(target))
            return;

        if (!_interaction.InRangeUnobstructed(user, target))
            return;

        if (!TryComp<HandsComponent>(user, out var hands))
            return;

        foreach (var held in _hands.EnumerateHeld((user, hands)))
        {
            if (!CanToolOperateOn(held, target))
                continue;

            _sharedUi.TryOpenUi(target, SurgeryUIKey.Key, user);
            RefreshUI(target);
            return;
        }
    }
}
