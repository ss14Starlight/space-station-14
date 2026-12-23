using Content.Server._Starlight.NPC.Systems;
using Content.Server._Starlight.Speech.EntitySystems;
using Content.Server.Speech.EntitySystems;
using Content.Server.Speech.Muting;
using Content.Shared._Starlight.Actions.Events;
using Content.Shared._Starlight.Speech.Components;
using Content.Shared.Actions.Components;
using Content.Shared.Actions.Events;
using Content.Shared.Chat;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Rejuvenate;
using Content.Shared.Speech.Components;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

// ReSharper disable once CheckNamespace
namespace Content.Server.Speech;

public sealed partial class EmotesMenuSystem
{
    [Dependency] private IGameTiming _gameTiming = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private NPCFleeSystem _npcFlee = default!;

    private static readonly ProtoId<EmotePrototype> DragonRoar = "DragonRoar";

    // Antagonist assignment can replace ActionGrant, so the trait owns its roar button.
    [SubscribeLocalEvent]
    private void OnRoarMapInit(Entity<DrakariRoarComponent> ent, ref MapInitEvent args)
        => _actions.AddAction(ent.Owner, ref ent.Comp.ActionEntity, ent.Comp.Action);

    [SubscribeLocalEvent]
    private void OnRoarShutdown(Entity<DrakariRoarComponent> ent, ref ComponentShutdown args)
    {
        _actions.RemoveAction(ent.Comp.ActionEntity);
        QueueDel(ent.Comp.ActionEntity);
    }

    [SubscribeLocalEvent]
    private void OnBeforeDragonRoar(Entity<VocalComponent> ent, ref BeforeEmoteEvent args)
    {
        if (args.Emote.ID != DragonRoar)
            return;

        // A replacement tongue can bypass the whitelist or lack the roar sound.
        if (!TryComp<DrakariRoarComponent>(ent, out var roar) ||
            _gameTiming.CurTime < roar.NextRoar ||
            ent.Comp.EmoteSounds is not { } sounds ||
            !_prototypeManager.Index(sounds).Sounds.ContainsKey(DragonRoar))
        {
            args.Cancel();
        }
    }

    [SubscribeLocalEvent(after: [typeof(MutingSystem)], before: [typeof(MumbleAccentSystem), typeof(VocalSystem)])]
    private void OnDragonRoar(Entity<DrakariRoarComponent> ent, ref EmoteEvent args)
    {
        if (args.Handled || args.Emote.ID != DragonRoar ||
            !TryComp<VocalComponent>(ent, out var vocal) ||
            vocal.EmoteSounds is not { } sounds)
            return;

        // The normal voice variation can raise the pitch above the original recording.
        var pitch = _random.NextFloat(ent.Comp.MinPitch, ent.Comp.MaxPitch);
        var audio = AudioParams.Default.WithPitchScale(pitch);
        if (!_chat.TryPlayEmoteSound(ent.Owner, _prototypeManager.Index(sounds), args.Emote, audio))
            return;

        args.Handled = true;
        _npcFlee.FleeInRange(ent.Owner, ent.Comp.FleeRadius, ent.Comp.FleeDuration, _prototypeManager.Index(ent.Comp.FleeTargets));

        // A typed or radial emote must also start the action bar cooldown.
        var now = _gameTiming.CurTime;
        ent.Comp.NextRoar = now + ent.Comp.Cooldown;
        foreach (var action in _actions.GetActions(ent.Owner))
        {
            if (_actions.GetEvent(action) is PlayEmoteActionEvent emote && emote.ProtoId == DragonRoar)
                _actions.SetCooldown((action.Owner, action.Comp), now, ent.Comp.NextRoar);
        }
    }

    [SubscribeLocalEvent]
    private void OnBindDragonRoar(Entity<ActionComponent> ent, ref ActionSetEventEvent args)
    {
        if (args.Event is not PlayEmoteActionEvent emote ||
            emote.ProtoId != DragonRoar ||
            !TryComp<DrakariRoarComponent>(ent.Comp.AttachedEntity, out var roar) ||
            _gameTiming.CurTime >= roar.NextRoar)
            return;

        _actions.SetCooldown(ent.Owner, roar.NextRoar - roar.Cooldown, roar.NextRoar);
    }

    [SubscribeLocalEvent]
    private void OnRejuvenate(Entity<DrakariRoarComponent> ent, ref RejuvenateEvent args)
        => ent.Comp.NextRoar = _gameTiming.CurTime;
}
