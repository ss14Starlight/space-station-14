using Content.Shared._Starlight.Cyberspace;
using Content.Shared._Starlight.Cyberspace.Components;
using Content.Shared._Starlight.Cyberspace.Events;
using Content.Shared.Eye;
using Robust.Server.Audio;
using Robust.Shared.Audio;
using Robust.Shared.Player;

namespace Content.Server._Starlight.Cyberspace;

public sealed partial class CyberspaceSystem
{
    [Dependency] private AudioSystem _audio = default!;

    private static readonly SoundSpecifier HackStartSound = new SoundPathSpecifier("/Audio/Machines/scanning.ogg", AudioParams.Default.WithVolume(-4f));
    private static readonly SoundSpecifier HackCompleteSound = new SoundPathSpecifier("/Audio/Machines/high_tech_confirm.ogg");
    private static readonly SoundSpecifier HackFailSound = new SoundPathSpecifier("/Audio/Machines/buzz-two.ogg", AudioParams.Default.WithVolume(-3f));
    private static readonly SoundSpecifier HitSound = new SoundCollectionSpecifier("sparks", AudioParams.Default.WithVolume(-6f).WithVariation(0.15f));
    private static readonly SoundSpecifier DisconnectSound = new SoundPathSpecifier("/Audio/Machines/energyshield_down.ogg");
    private static readonly SoundSpecifier PulseSound = new SoundPathSpecifier("/Audio/Machines/sonar-ping.ogg");
    private static readonly SoundSpecifier HoneypotSound = new SoundPathSpecifier("/Audio/Machines/anomaly_sync_connect.ogg", AudioParams.Default.WithVolume(-4f));
    private static readonly SoundSpecifier QuarantineSound = new SoundPathSpecifier("/Audio/Machines/door_lock_on.ogg");
    private static readonly SoundSpecifier OverloadSound = new SoundPathSpecifier("/Audio/Effects/tesla.ogg", AudioParams.Default.WithVolume(-8f));
    private static readonly SoundSpecifier CloakSound = new SoundPathSpecifier("/Audio/Effects/stealthoff.ogg");
    private static readonly SoundSpecifier ShieldSound = new SoundPathSpecifier("/Audio/Machines/phasein.ogg", AudioParams.Default.WithVolume(-4f));
    private static readonly SoundSpecifier ReflectSound = new SoundPathSpecifier("/Audio/Machines/energyshield_parry.ogg", AudioParams.Default.WithVolume(-4f));
    private static readonly SoundSpecifier OverheatSound = new SoundPathSpecifier("/Audio/Machines/alarm.ogg", AudioParams.Default.WithVolume(-6f));

    /// <summary>
    /// Minimum time between two intrusion pings from the same source, so a fight does not spam the AI.
    /// </summary>
    private static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(3);

    private readonly Dictionary<EntityUid, TimeSpan> _lastPing = new();

    /// <summary>
    /// Plays a sound that only players who see the net can hear. The crew next to a hacked APC hears nothing.
    /// </summary>
    private void PlayCyberSound(SoundSpecifier sound, EntityUid at)
    {
        var filter = Filter.Pvs(at, entityManager: EntityManager).RemoveWhere(session => !CanSeeNet(session));
        _audio.PlayEntity(sound, filter, at, true);
    }

    /// <summary>
    /// Plays a sound for one player only, wherever they are.
    /// </summary>
    private void PlayPersonalSound(SoundSpecifier sound, EntityUid player)
    {
        if (TryComp<ActorComponent>(player, out var actor))
            _audio.PlayGlobal(sound, actor.PlayerSession);
    }

    private bool CanSeeNet(ICommonSession session)
        => session.AttachedEntity is { } entity
           && TryComp<EyeComponent>(entity, out var eye)
           && (eye.VisibilityMask & (int) VisibilityFlags.Net) != 0;

    /// <summary>
    /// Tells every station AI that something hostile happened in the net at this spot.
    /// </summary>
    private void SendIntrusionPing(EntityUid source, CyberFaction faction, bool force = false)
    {
        // Only the hacker is an intruder. Abductors stay quiet so their mask means something.
        if (faction != CyberFaction.Syndicate)
            return;

        var now = _timing.CurTime;
        if (!force && _lastPing.TryGetValue(source, out var last) && now - last < PingInterval)
            return;

        _lastPing[source] = now;

        var ev = new CyberIntrusionPingEvent(GetNetCoordinates(Transform(source).Coordinates));
        var query = EntityQueryEnumerator<CyberComputeComponent, ActorComponent>();
        while (query.MoveNext(out _, out _, out var actor))
        {
            RaiseNetworkEvent(ev, actor.PlayerSession);
        }
    }

    private const float ExposedHackSlowdown = 1.5f;

    private bool IsExposed(Entity<Content.Shared._Starlight.Cyberspace.Hacking.CyberRigComponent> rig)
        => rig.Comp.ExposedUntil > _timing.CurTime;
}
