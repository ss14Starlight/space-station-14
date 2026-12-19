using Content.Shared._Starlight.Antags.Abductor.Components;
using Content.Shared._Starlight.Antags.Abductor.EntitySystems;
using Content.Shared._Starlight.Computers.RemoteEye.Components;

namespace Content.Server._Starlight.Antags.Abductor.EntitySystems;

public sealed partial class AbductorSystem : SharedAbductorSystem
{
    public void InitializeObserve() =>
        SubscribeLocalEvent<AbductorObserveAllyEvent>(OnObserveAlly);

    private void OnObserveAlly(AbductorObserveAllyEvent ev)
    {
        if (!TryComp<RemoteEyeActorComponent>(ev.Performer, out var actor)
            || actor.RemoteEntity is not { Valid: true } eye)
            return;

        var eyeMap = Transform(eye).MapUid;

        var candidates = new List<EntityUid>();

        var bodyQuery = EntityQueryEnumerator<AbductorComponent>();
        while (bodyQuery.MoveNext(out var uid, out _))
        {
            if (uid != ev.Performer && Transform(uid).MapUid == eyeMap)
                candidates.Add(uid);
        }

        var eyeQuery = EntityQueryEnumerator<RemoteEyeSourceContainerComponent>();
        while (eyeQuery.MoveNext(out var uid, out var source))
        {
            if (uid != eye
                && source.Actor is { } rider
                && rider != ev.Performer
                && HasComp<AbductorComponent>(rider)
                && Transform(uid).MapUid == eyeMap)
                candidates.Add(uid);
        }

        if (candidates.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("abductor-observe-none"), eye, ev.Performer);
            return;
        }

        candidates.Sort();

        var cycle = EnsureComp<AbductorObserveCycleComponent>(eye);
        cycle.Index = (cycle.Index + 1) % candidates.Count;

        _xformSys.SetCoordinates(eye, Transform(candidates[cycle.Index]).Coordinates);
        ev.Handled = true;
    }
}
