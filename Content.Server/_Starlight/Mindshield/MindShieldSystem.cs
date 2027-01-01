using Content.Server._Starlight.Achievement;
using Content.Shared._Starlight.Implants.Components;
using Content.Shared._Starlight.Revolutionary.Components;
using Content.Shared.Implants;
using Content.Shared.Mindshield.Components;
using Content.Shared.NPC.Prototypes;
using Content.Shared.NPC.Systems;
using Content.Shared.Popups;
using Content.Shared.Revolutionary.Components;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Server.Mindshield;

public sealed partial class MindShieldSystem
{
    [Dependency] private AchievementSystem _achievements = default!;
    [Dependency] private NpcFactionSystem _npcFaction = default!;

    private static readonly ProtoId<NpcFactionPrototype> ShieldedFaction = "Shielded";
    private static readonly ProtoId<NpcFactionPrototype> RevolutionaryFaction = "Revolutionary";

    private void OnAttemptImplant(EntityUid uid, MindShieldImplantComponent comp, AddImplantAttemptEvent args)
    {
        if (args.User != args.Target) // Prevent that we just Implant ourself for Achivements
        {
            if (HasComp<HeadRevolutionaryComponent>(args.Target))
                _achievements.QueueUnlockAchievement(args.User, "beyond_reasonable_doubt");

            if (HasComp<BrighteyeComponent>(args.Target))
            {
                _achievements.QueueUnlockAchievement(args.User, "mindshield_failure");
                _achievements.QueueUnlockAchievement(args.Target, "lightwalker_enforcement");
            }
        }

        if (HasComp<MindControlComponent>(args.Target)) // this SHOULD just be a yml blacklist on the implanter, but it refuses to work T-T
        {
            _popupSystem.PopupEntity(Loc.GetString("mind-control-prevents-mindshield"), args.User, args.User, PopupType.Small);
            args.Cancel();
        }
    }

    private void SetupMindShield(Entity<MindShieldImplantComponent> implant, EntityUid implanted, MindShieldComponent mindShield)
    {
        if (!HasComp<HeadRevolutionaryComponent>(implanted))
            _npcFaction.AddFaction(implanted, ShieldedFaction);

        mindShield.MindShieldStatusIcon = implant.Comp.MindShieldStatusIcon;
        Dirty(implanted, mindShield);
    }

    private void RemoveRevolutionaryStatus(EntityUid implanted)
    {
        RemCompDeferred<RevolutionaryComponent>(implanted);
        RemCompDeferred<RevolutionaryConverterComponent>(implanted);
        _npcFaction.RemoveFaction(implanted, RevolutionaryFaction);
    }
}
