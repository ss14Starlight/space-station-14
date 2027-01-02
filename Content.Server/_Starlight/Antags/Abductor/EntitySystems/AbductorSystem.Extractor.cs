using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Interaction;
using Content.Shared.DoAfter;
using Content.Shared.Body.Systems;
using Content.Shared.Body.Organ;
using Content.Shared._Starlight.Antags.Abductor.EntitySystems;
using Content.Shared._Starlight.Antags.Abductor.Components;
using Content.Shared._Starlight.Medical.Surgery.Components;
using Content.Shared._Starlight.Medical.Surgery.Events;

namespace Content.Server._Starlight.Antags.Abductor.EntitySystems;

public sealed partial class AbductorSystem : SharedAbductorSystem
{

    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private ISharedAdminLogManager _admin = default!;

    public void InitializeExtractor()
    {
        SubscribeLocalEvent<AbductorExtractorComponent, AfterInteractEvent>(OnExtractorInteract);

        SubscribeLocalEvent<AbductorExtractorComponent, AbductorExtractDoAfterEvent>(OnExtractDoAfter);
    }

    private void OnExtractorInteract(Entity<AbductorExtractorComponent> ent, ref AfterInteractEvent args)
    {
        if (!_actionBlockerSystem.CanInstrumentInteract(args.User, args.Used, args.Target)
            || !args.Target.HasValue
            || !_body.TryGetOrgansWithComponent<OrganHeartComponent>(args.Target.Value, out var hearts) // Wizden
            || hearts.Count < 1)
            return;

        if (HasComp<SurgeryTargetComponent>(args.Target))
            Extract(ent, args.Target.Value, args.User);
    }

    public void Extract(Entity<AbductorExtractorComponent> ent, EntityUid target, EntityUid user)
    {
        var time = TimeSpan.FromSeconds(2);

        var doAfter = new DoAfterArgs(EntityManager, user, time, new AbductorExtractDoAfterEvent(), ent, target, ent.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            DistanceThreshold = 1f
        };
        _admin.Add(LogType.InteractUsing, LogImpact.Low, $"{ToPrettyString(user)} trying to use extractor {ToPrettyString(ent.Owner)} for extracting heart from {ToPrettyString(target)}.");
        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnExtractDoAfter(Entity<AbductorExtractorComponent> ent, ref AbductorExtractDoAfterEvent args)
    {
        if (args.Cancelled
            || args.Target == null
            || !_body.TryGetOrgansWithComponent<OrganHeartComponent>(args.Target.Value, out var hearts))
            return;

        _admin.Add(LogType.InteractUsing, LogImpact.Low, $"Heart successfully extracted from {ToPrettyString(args.Target.Value)} using {ToPrettyString(ent.Owner)} by {ToPrettyString(args.User)}");

        foreach (var heart in hearts)
        {
            var bodyPart = Transform(heart).ParentUid;
            if (!_body.RemoveOrgan(heart, _entityManager.GetComponent<OrganComponent>(heart)))
                continue;

            var extracted = new SurgeryOrganExtracted(args.Target.Value, bodyPart, heart, args.User);
            RaiseLocalEvent(heart, ref extracted);
        }
    }
}
