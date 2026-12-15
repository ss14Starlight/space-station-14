using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.CosmicCult.Components;
using Content.Shared._Starlight.CosmicCult.Prototypes;
using Content.Shared.Actions;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Physics.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared._Starlight.CosmicCult;

public abstract partial class SharedMonumentSystem : EntitySystem
{
    [Dependency] private IComponentFactory _componentFactory = default!;
    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedCosmicCultSystem _cosmicCult = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;

    public override void Initialize()
    {
        base.Initialize();
        Subs.CVar(_config, StarlightCCVars.CosmicCultInfluenceCostModifier, value => _influenceCostModifier = value, true);
        SubscribeLocalEvent<MonumentComponent, BoundUIOpenedEvent>(OnUIOpened);
        SubscribeLocalEvent<MonumentComponent, GlyphSelectedMessage>(OnGlyphSelected);
        SubscribeLocalEvent<MonumentComponent, GlyphRemovedMessage>(OnGlyphRemove);
        SubscribeLocalEvent<MonumentComponent, InfluenceSelectedMessage>(OnInfluenceSelected);
        SubscribeLocalEvent<MonumentOnDespawnComponent, TimedDespawnEvent>(OnTimedDespawn);
        SubscribeLocalEvent<MonumentCollisionComponent, PreventCollideEvent>(OnPreventCollide);
        SubscribeLocalEvent<MonumentComponent, InteractUsingEvent>(OnInfuseHeldEntropy);
        SubscribeLocalEvent<MonumentComponent, GetVerbsEvent<AlternativeVerb>>(AddInfuseEntropyVerb);
    }

    private float _influenceCostModifier = 1f; // control via cvar cosmiccult.influence_cost_modifier

    // Entropy cost of an ability after cosmiccult.influence_cost_modifier, rounded up
    public int GetInfluenceCost(InfluencePrototype proto)
        => Math.Max(0, (int)Math.Ceiling(proto.Cost * _influenceCostModifier));

    private void OnTimedDespawn(Entity<MonumentOnDespawnComponent> ent, ref TimedDespawnEvent args)
    {
        if (!TryComp(ent, out TransformComponent? xform))
            return;

        var monument = Spawn(ent.Comp.Prototype, xform.Coordinates);
        var evt = new CosmicCultAssociateRuleEvent(ent, monument);
        RaiseLocalEvent(ref evt);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var query = EntityQueryEnumerator<MonumentTransformingComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (_timing.CurTime < comp.EndTime)
                continue;
            _appearance.SetData(uid, MonumentVisuals.Transforming, false);
            RemComp<MonumentTransformingComponent>(uid);
        }
    }

    /// <summary>
    /// Ensures that Cultists can't walk through The Monument and allows non-cultists to walk through the space.
    /// </summary>
    private void OnPreventCollide(EntityUid uid, MonumentCollisionComponent _, ref PreventCollideEvent args) // Starlight Edit: comp -> _
    {
        if (!_cosmicCult.EntitySeesCult(args.OtherEntity)) // Starlight Edit: Removed ``&& !comp.HasCollision``
            args.Cancelled = true;
    }

    private void AddInfuseEntropyVerb(Entity<MonumentComponent> uid, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanComplexInteract)
            return;
        if (TryComp<CosmicCultComponent>(args.User, out var cultComp) && cultComp.EntropyStored > 0)
        {
            var user = args.User;
            AlternativeVerb infuse = new()
            {
                Text = Loc.GetString("verb-infuse-entropy"),
                Message = Loc.GetString("verb-infuse-entropy-description"),
                Icon = new SpriteSpecifier.Rsi(new ResPath("/Textures/_Starlight/CosmicCult/Icons/objectives.rsi"),"siphon"),
                Act = () => AddEntropy(uid, (user, cultComp))
            };
            args.Verbs.Add(infuse);
        }
    }

    private void OnInfuseHeldEntropy(Entity<MonumentComponent> uid, ref InteractUsingEvent args)
    {
        if (!HasComp<CosmicEntropyMoteComponent>(args.Used) || !TryComp<CosmicCultComponent>(args.User, out var cultComp) || !uid.Comp.Enabled || args.Handled)
        {
            if (_net.IsServer)
                _popup.PopupEntity(Loc.GetString("cosmiccult-entropy-unavailable"), args.User, args.User);
            return;
        }
        args.Handled = AddEntropy(uid, args.Used, (args.User, cultComp));
    }

    /// <summary>
    /// Method for adding the Cultist's internal Entropy to The Monument.
    /// </summary>
    private bool AddEntropy(Entity<MonumentComponent> monument, Entity<CosmicCultComponent> cultist)
    {
        _audio.PlayPredicted(monument.Comp.InfusionSFX, monument, cultist);
        if (_net.IsServer)
            _popup.PopupEntity(Loc.GetString("cosmiccult-entropy-inserted", ("count", cultist.Comp.EntropyStored)), cultist, cultist);
        monument.Comp.TotalEntropy += cultist.Comp.EntropyStored;
        cultist.Comp.EntropyStored = 0;
        Dirty(cultist, cultist.Comp);
        Dirty(monument, monument.Comp);
        AfterInfuse(monument);
        return true;
    }

    /// <summary>
    /// Method for adding itemized Entropy to The Monument.
    /// </summary>
    private bool AddEntropy(Entity<MonumentComponent> monument, EntityUid entropy, Entity<CosmicCultComponent> cultist)
    {
        var quant = TryComp<StackComponent>(entropy, out var stackComp) ? stackComp.Count : 1;
        monument.Comp.TotalEntropy += quant;
        cultist.Comp.EntropyBudget += quant;

        Dirty(cultist, cultist.Comp);
        Dirty(monument, monument.Comp);

        _audio.PlayPredicted(monument.Comp.InfusionSFX, monument, cultist);
        if (_net.IsServer)
        {
            _popup.PopupEntity(Loc.GetString("cosmiccult-entropy-inserted", ("count", quant)), cultist, cultist);
            QueueDel(entropy);
        }
        AfterInfuse(monument);
        return true;
    }

    protected virtual void AfterInfuse(Entity<MonumentComponent> monument) { }

    private void OnUIOpened(Entity<MonumentComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (!_ui.IsUiOpen(ent.Owner, MonumentKey.Key))
            return;

        if (ent.Comp.Enabled && _cosmicCult.EntityIsCultist(args.Actor))
            _ui.SetUiState(ent.Owner, MonumentKey.Key, new MonumentBuiState(ent.Comp));
        else
            _ui.CloseUi(ent.Owner, MonumentKey.Key); //close the UI if the monument isn't available
    }

    #region UI listeners
    private void OnGlyphSelected(Entity<MonumentComponent> ent, ref GlyphSelectedMessage args)
    {
        ent.Comp.SelectedGlyph = args.GlyphProtoId;

        if (!_prototype.TryIndex(args.GlyphProtoId, out var proto))
            return;

        var xform = Transform(ent);

        if (!TryComp<MapGridComponent>(xform.GridUid, out var grid))
            return;

        var localTile = _map.GetTileRef(xform.GridUid.Value, grid, xform.Coordinates);
        var targetIndices = localTile.GridIndices + new Vector2i(0, -1);

        if (ent.Comp.CurrentGlyph is not null)
        {
            QueueDel(ent.Comp.CurrentGlyph);
            ent.Comp.CurrentGlyph = null;
        }

        var glyphEnt = Spawn(proto.Entity, _map.ToCenterCoordinates(xform.GridUid.Value, targetIndices, grid));
        ent.Comp.CurrentGlyph = glyphEnt;
        var evt = new CosmicCultAssociateRuleEvent(ent, glyphEnt);
        RaiseLocalEvent(ref evt);

        _ui.SetUiState(ent.Owner, MonumentKey.Key, new MonumentBuiState(ent.Comp));
    }

    private void OnGlyphRemove(Entity<MonumentComponent> ent, ref GlyphRemovedMessage args)
    {
        if (ent.Comp.CurrentGlyph is not null)
        {
            QueueDel(ent.Comp.CurrentGlyph);
            ent.Comp.CurrentGlyph = null;
        }

        _ui.SetUiState(ent.Owner, MonumentKey.Key, new MonumentBuiState(ent.Comp));
    }

    private void OnInfluenceSelected(Entity<MonumentComponent> ent, ref InfluenceSelectedMessage args)
    {
        if (!_prototype.TryIndex(args.InfluenceProtoId, out var proto) || !TryComp<ActivatableUIComponent>(ent, out var uiComp) || !TryComp<CosmicCultComponent>(args.Actor, out var cultComp))
            return;

        var cost = GetInfluenceCost(proto);
        if (cultComp.EntropyBudget < cost || cultComp.OwnedInfluences.Contains(proto))
            return;

        cultComp.OwnedInfluences.Add(proto);

        if (proto.InfluenceType == "influence-type-active")
        {
            var actionEnt = _actions.AddAction(args.Actor, proto.Action);
            cultComp.ActionEntities.Add(actionEnt);
        }
        else if (proto.InfluenceType == "influence-type-passive")
        {
            UnlockPassive(args.Actor, proto); //Not unlocking an action? call the helper function to add the influence's passive effects
        }

        cultComp.EntropyBudget -= cost;
        Dirty(args.Actor, cultComp); //force an update to make sure that the client has the correct set of owned abilities

        _ui.SetUiState(ent.Owner, MonumentKey.Key, new MonumentBuiState(ent.Comp));
    }
    #endregion

    private void UnlockPassive(EntityUid cultist, InfluencePrototype proto)
    {
        if (proto.Add != null)
        {
            foreach (var reg in proto.Add.Values)
            {
                var compType = reg.Component.GetType();
                if (HasComp(cultist, compType))
                    continue;
                AddComp(cultist, _componentFactory.GetComponent(compType));
            }
        }

        if (proto.Remove != null)
        {
            foreach (var reg in proto.Remove.Values)
            {
                RemComp(cultist, reg.Component.GetType());
            }
        }
    }
}
