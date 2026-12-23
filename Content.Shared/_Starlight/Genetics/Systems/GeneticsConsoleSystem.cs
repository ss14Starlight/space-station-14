using System.Linq;
using Content.Shared._Starlight.Genetics.Components;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared._Starlight.Time;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Containers;
using Robust.Shared.Network;

namespace Content.Shared._Starlight.Genetics.Systems;

public sealed partial class GeneticsConsoleSystem : EntitySystem
{
    [Dependency] private MetaDataSystem _meta = null!;
    [Dependency] private SharedTimeSystem _sTime = null!;
    [Dependency] private SharedPopupSystem _popup = null!;
    [Dependency] private GeneSamplerSystem _sampler = null!;
    [Dependency] private IndividualGeneSystem _iGene = null!;
    [Dependency] private SharedContainerSystem _container = null!;
    [Dependency] private SharedUserInterfaceSystem _ui = null!;
    [Dependency] private INetManager _net = null!;

    [SubscribeLocalEvent]
    private void OnMapInit(Entity<GeneticsConsoleComponent> ent, ref MapInitEvent args)
    {
        if (_net.IsClient) return; // Only do this part server-side.
        foreach (var gene in ent.Comp.DefaultGenes.Select(proto => _iGene.GeneFromSample(proto)))
        {
            if (gene is null) continue;
            ent.Comp.AllGenes.Add(gene.Value);
        }
        SetStatus(ent, null);
        Dirty(ent);
    }

    [SubscribeLocalEvent]
    private void OnComponentShutdown(Entity<GeneticsConsoleComponent> ent, ref ComponentShutdown args)
    {
        // Genes are shared, so they are not deleted with the console; the cleanup timer deletes any nothing holds.
        foreach (var gene in ent.Comp.AllGenes)
            _iGene.ScheduleCleanup(gene);
    }

    [SubscribeLocalEvent(before: [typeof(SharedUserInterfaceSystem)])]
    private void OnInteractUsing(Entity<GeneticsConsoleComponent> ent, ref InteractUsingEvent args)
    {
        if (!TryComp<GeneSamplerComponent>(args.Used, out var geneSamplerComponent)) return;
        var count = 0;
        foreach (var gene in from gene in geneSamplerComponent.Genes
                 let comp = Comp<IndividualGeneComponent>(gene)
                 where !IsIdenticalInPool(ent, (gene, comp))
                 select gene)
        {
            count++;
            ent.Comp.AllGenes.Add(gene);
        }

        _popup.PopupPredicted(
            Loc.GetString(ent.Comp.SamplerInsertPopup ?? string.Empty, ("amount", count > 0 ? count.ToString() : "No")),
            ent, args.User);
        Dirty(ent);

        // Remove from container before deletion because prediction skill issue otherwise
        _container.TryRemoveFromContainer(args.Used, true);
        QueueDel(args.Used);
        args.Handled = true;
    }

    [SubscribeLocalEvent]
    private void OnStageGene(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleStageGeneMessage args)
    {
        if (!TryComp<UserInterfaceComponent>(ent, out var ui)) return;
        if (!TryGetEntity(args.Uid, out var uid)) return;
        if (!ent.Comp.AllGenes.Contains(uid.Value)) return;

        ent.Comp.InputGenes.Add(uid.Value);
        Dirty(ent);

        RefreshUI((ent, ui), args);
    }

    [SubscribeLocalEvent]
    private void OnUnstageGene(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleUnstageGeneMessage args)
    {
        if (!TryComp<UserInterfaceComponent>(ent, out var ui)) return;
        if (!TryGetEntity(args.Uid, out var uid)) return;

        ent.Comp.InputGenes.Remove(uid.Value);
        Dirty(ent);

        RefreshUI((ent, ui), args);
    }

    [SubscribeLocalEvent]
    private void OnSetSortIndex(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleSetSortIndex args)
    {
        if (!TryComp<UserInterfaceComponent>(ent, out var ui)) return;

        if (args.Panel == 0) ent.Comp.GenePoolSortIndex = args.Index;
        else ent.Comp.InputGenesSortIndex = args.Index;
        Dirty(ent);

        RefreshUI((ent, ui), args);
    }

    [SubscribeLocalEvent]
    private void OnRenameGenome(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleRenameGeneMessage args)
    {
        if (!TryComp<UserInterfaceComponent>(ent, out var ui)) return;
        if (!TryGetEntity(args.Uid, out var uid)) return;
        if (!TryComp<IndividualGeneComponent>(uid, out var gene)) return;

        var newName = CapName(args.NewName);
        gene.Name = newName;
        _meta.SetEntityName(uid.Value, $"{newName} ({gene.TechnicalName})");
        Dirty(uid.Value, gene); // the gene is shared, so every holder sees the new name
        Dirty(ent);

        RefreshUI((ent, ui), args);
    }

    [SubscribeLocalEvent]
    private void OnClearInputs(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleClearInputsMessage args)
    {
        if (!TryComp<UserInterfaceComponent>(ent, out var ui)) return;

        ent.Comp.InputGenes.Clear();
        Dirty(ent);

        RefreshUI((ent, ui), args);
    }

    [SubscribeLocalEvent]
    private void OnDeleteGene(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleDeleteGeneMessage args)
    {
        if (!TryComp<UserInterfaceComponent>(ent, out var ui)) return;
        if (!TryGetEntity(args.Uid, out var uid)) return;

        // Only forget the gene here: it may be shared, and the cleanup timer deletes it if nothing else holds it.
        if (!ent.Comp.AllGenes.Remove(uid.Value)) return;
        ent.Comp.InputGenes.Remove(uid.Value);
        _iGene.ScheduleCleanup(uid.Value);
        Dirty(ent);
        RefreshUI((ent, ui), args);
    }

    [SubscribeLocalEvent]
    private void OnDispenseSampler(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleDispenseSamplerMessage args)
    {
        if (!TryComp<UserInterfaceComponent>(ent, out var ui)) return;
        var sampler = PredictedSpawnAtPosition(ent.Comp.SamplerPrototype, Transform(ent).Coordinates);

        if (!TryGetEntity(args.Uid, out var uid)) return;
        {
            // Store a reference to the gene in the applicator
            if (!ent.Comp.AllGenes.Contains(uid.Value)) return;
            if (!TryComp<GeneSamplerComponent>(sampler, out var comp)) return;
            _sampler.SetGene((sampler, comp), uid.Value);
        }

        _popup.PopupPredicted(Loc.GetString(ent.Comp.SamplerDispensePopup ?? string.Empty), ent, args.Actor);
        RefreshUI((ent, ui), args);
    }

    [SubscribeLocalEvent]
    private void OnSaveGene(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleSaveGeneMessage args)
    {
        if (!TryComp<UserInterfaceComponent>(ent, out var ui)) return;

        // Create and save gene
        var gene = _iGene.GenerateGeneFromTraits(args.Traits, args.Name is null ? null : CapName(args.Name));
        ent.Comp.AllGenes.Add(gene);

        // TODO: Probably do this in individual gene system iunno...
        // Add direct ancestors, then add the ancestors from the ancestor genes.
        foreach (var ancestor in args.Ancestors.Select(GetEntity))
        {
            if (!TryComp<IndividualGeneComponent>(ancestor, out var comp)) continue;
            gene.Comp.AncestorGenes.Add(comp.TechnicalName);
            foreach (var grandAncestor in comp.AncestorGenes) gene.Comp.AncestorGenes.Add(grandAncestor);
        }

        SetStatus(ent,
            Loc.GetString("genetics-ui-status-save-gene", ("gene", gene.Comp.Name ?? gene.Comp.TechnicalName)));

        Dirty(ent);
        RefreshUI((ent, ui), args);
    }

    [SubscribeLocalEvent]
    private void OnUpdateStatus(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleUpdateStatusMessage args)
    {
        if (!TryComp<UserInterfaceComponent>(ent, out var ui)) return;
        SetStatus(ent, args.StatusMessage);
        RefreshUI((ent, ui), args);
    }

    private void SetStatus(Entity<GeneticsConsoleComponent> ent, string? status)
    {
        var time = _sTime.GetStationTime();
        ent.Comp.ConsoleStatus =
            $"[{time.Date} - {time.Time:hh\\:mm}]: {status ?? Loc.GetString("genetics-ui-status-fallback")}";

        Dirty(ent);
    }

    private void RefreshUI(Entity<UserInterfaceComponent?> ent, BoundUserInterfaceMessage args) =>
        _ui.RaiseUiMessage(ent, GeneticsConsoleUiKey.Key, new GeneticsConsoleRefreshUiMessage
        {
            Actor = args.Actor
        });

    private static string CapName(string name) =>
        name.Length > IndividualGeneComponent.MaxNameLength ? name[..IndividualGeneComponent.MaxNameLength] : name;

    private bool IsIdenticalInPool(Entity<GeneticsConsoleComponent> ent, Entity<IndividualGeneComponent> gene) =>
        ent.Comp.AllGenes.Any(existing =>
        {
            var comp = Comp<IndividualGeneComponent>(existing);
            return _iGene.IsIdentical((existing, comp), gene);
        });
}
