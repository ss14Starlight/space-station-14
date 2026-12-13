using System.Linq;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.Popups;
using Content.Shared.Body.Part;
using Content.Shared._Starlight.Medical.Surgery;
using Content.Shared._Starlight.Medical.Surgery.Events;
using Content.Shared.Interaction;
using Content.Shared.Prototypes;
using Content.Shared.Bed.Sleep;
using Content.Shared.Chat;
using Robust.Shared.Player;
using Robust.Server.Containers;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using Content.Shared.Damage.Systems;
using Content.Shared.StatusEffectNew;
using Content.Server._Starlight.Medical.Body.Systems;
using Content.Shared._Starlight.Medical.Surgery.Components;

namespace Content.Server._Starlight.Medical.Surgery;
// Based on the RMC14.
// https://github.com/RMC-14/RMC-14
public sealed partial class SurgerySystem : SharedSurgerySystem
{
    [Dependency] private BodySystem _body = default!;
    [Dependency] private DamageableSystem _damageableSystem = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private ContainerSystem _containers = default!;
    [Dependency] private SleepingSystem _sleeping = default!;
    [Dependency] private StatusEffectsSystem _statusEffects = default!;

    private readonly List<EntProtoId> _surgeries = [];
    public override void Initialize()
    {
        base.Initialize();
        InitializeSteps();

        SubscribeLocalEvent<SurgeryToolComponent, AfterInteractEvent>(OnToolAfterInteract);
        SubscribeNetworkEvent<SetSurgeryUiAccessEvent>(OnSetSurgeryUiAccess);
        SubscribeNetworkEvent<RequestSurgeryAltOpenHint>(OnRequestSurgeryAltOpenHint);

        LoadPrototypes();
    }

    protected override void RefreshUI(EntityUid body)
    {
        if (!HasComp<SurgeryTargetComponent>(body))
            return;

        var surgeries = new Dictionary<NetEntity, List<(EntProtoId, string suffix, bool isCompleted)>>();
        if (HasComp<BodyPartComponent>(body))
        {
            AddSurgeries(body, body, surgeries);
        }
        else
        {
            foreach (var part in _body.GetBodyChildren(body))
            {
                AddSurgeries(part.Id, body, surgeries);
            }
        }

        _ui.SetUiState(body, SurgeryUIKey.Key, new SurgeryBuiState() { Choices = surgeries });
    }

    private void AddSurgeries(EntityUid part, EntityUid body, Dictionary<NetEntity, List<(EntProtoId, string suffix, bool isCompleted)>> surgeries)
    {
        if (!TryComp<SurgeryProgressComponent>(part, out var progress))
        {
            progress = new SurgeryProgressComponent();
            AddComp(part, progress);
        }

        foreach (var surgery in _surgeries)
        {
            if (!_entity.TryGetSingleton(surgery, out var surgeryEnt)
                || !TryComp(surgeryEnt, out SurgeryComponent? surgeryComp)
                || (surgeryComp.Requirement.Count() > 0 && !progress.CompletedSurgeries.Any(x => surgeryComp.Requirement.Contains(x))))
                continue;

            var ev = new SurgeryValidEvent(body, part);

            var isCompleted = progress.CompletedSurgeries.Contains(surgery);
            if (!progress.StartedSurgeries.Contains(surgery)
                && !isCompleted)
            {
                RaiseLocalEvent(surgeryEnt, ref ev);

                if (ev.Cancelled)
                    continue;
            }

            surgeries.GetOrNew(GetNetEntity(part)).Add((surgery, ev.Suffix, isCompleted));
        }
    }

    protected override void OnSurgeryPrototypesReloaded() => LoadPrototypes();

    private void OnSetSurgeryUiAccess(SetSurgeryUiAccessEvent args, EntitySessionEventArgs session)
    {
        if (session.SenderSession.AttachedEntity is not { } player)
            return;

        var comp = EnsureComp<SurgeryUiAccessComponent>(player);
        comp.Alternative = args.Alternative;
        Dirty(player, comp);
    }

    private void OnToolAfterInteract(Entity<SurgeryToolComponent> ent, ref AfterInteractEvent args)
    {
        var user = args.User;
        if (args.Handled ||
            !args.CanReach ||
            args.Target == null ||
            _ui.IsUiOpen(user, SurgeryUIKey.Key, user) ||
            !HasComp<SurgeryTargetComponent>(args.Target)) return;

        if (user == args.Target)
        {
            _popup.PopupEntity(Loc.GetString("surgery-self"), user, user);
            return;
        }

        if (TryComp<SurgeryUiAccessComponent>(user, out var access) && access.Alternative)
            return;

        args.Handled = true;
        _ui.OpenUi(args.Target.Value, SurgeryUIKey.Key, user);

        RefreshUI(args.Target.Value);
    }

    private void OnRequestSurgeryAltOpenHint(RequestSurgeryAltOpenHint args, EntitySessionEventArgs session)
    {
        if (session.SenderSession.AttachedEntity is not { } user)
            return;

        if (!TryGetEntity(args.Tool, out var tool)
            || tool is not { } resolvedTool
            || !IsStandInOnlyTool(resolvedTool)
            || !TryComp<ActorComponent>(user, out var actor))
            return;

        var msg = Loc.GetString("surgery-alt-open-hint");
        _chatManager.ChatMessageToOne(ChatChannel.Server, msg, msg, user, false, actor.PlayerSession.Channel);
        RaiseNetworkEvent(new SurgeryAltOpenHintShown(), session.SenderSession);
    }

    private void LoadPrototypes()
    {
        _surgeries.Clear();

        foreach (var entity in _prototypes.EnumeratePrototypes<EntityPrototype>())
        {
            if (entity.HasComponent<SurgeryComponent>())
                _surgeries.Add(new EntProtoId(entity.ID));
        }
    }
}
