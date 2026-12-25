using System.Linq;
using Content.Shared._Starlight.Genetics.Components;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared._Starlight.Time;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Timing;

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
    [Dependency] private IGameTiming _timing = null!;

    /// <summary>
    /// The number of sorting modes the UI offers.
    /// </summary>
    private const int SortModeCount = 3;

    /// <summary>
    /// Status messages come from clients, so their length has to be limited.
    /// </summary>
    private const int MaxStatusLength = 200;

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
        if (args.Index is < 0 or >= SortModeCount) return;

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
        if (!ent.Comp.AllGenes.Contains(uid.Value)) return;
        if (!TryComp<IndividualGeneComponent>(uid, out var gene)) return;
        if (string.IsNullOrWhiteSpace(args.NewName)) return;

        var newName = CapName(args.NewName.Trim());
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
        if (!TryStartDispense(ent)) return;
        PredictedSpawnAtPosition(ent.Comp.SamplerPrototype, Transform(ent).Coordinates);

        _popup.PopupPredicted(Loc.GetString(ent.Comp.SamplerDispensePopup ?? string.Empty), ent, args.Actor);
        SetStatus(ent, Loc.GetString("genetics-ui-status-sampler-dispensed"));
        RefreshUI((ent, ui), args);
    }

    [SubscribeLocalEvent]
    private void OnPrintGenome(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsolePrintGenomeMessage args)
    {
        if (!TryComp<UserInterfaceComponent>(ent, out var ui)) return;
        if (ent.Comp.InputGenes.Count == 0) return;
        if (!TryStartDispense(ent)) return;

        var sampler = PredictedSpawnAtPosition(ent.Comp.SamplerPrototype, Transform(ent).Coordinates);
        if (!TryComp<GeneSamplerComponent>(sampler, out var comp)) return;

        // The genome is a set of references to the staged genes; FillGenes copies the set, so the inputs stay staged.
        _sampler.FillGenes((sampler, comp), ent.Comp.InputGenes);

        _popup.PopupPredicted(Loc.GetString(ent.Comp.GenomePrintPopup ?? string.Empty), ent, args.Actor);
        SetStatus(ent, Loc.GetString("genetics-ui-status-genome-printed", ("count", ent.Comp.InputGenes.Count)));
        RefreshUI((ent, ui), args);
    }

    [SubscribeLocalEvent]
    private void OnUpdateStatus(Entity<GeneticsConsoleComponent> ent, ref GeneticsConsoleUpdateStatusMessage args)
    {
        if (!TryComp<UserInterfaceComponent>(ent, out var ui)) return;
        var status = args.StatusMessage;
        if (status?.Length > MaxStatusLength)
            status = status[..MaxStatusLength];
        SetStatus(ent, status);
        RefreshUI((ent, ui), args);
    }

    /// <summary>
    /// Starts the cooldown shared by dispensing and printing. Returns false if it is still running.
    /// </summary>
    private bool TryStartDispense(Entity<GeneticsConsoleComponent> ent)
    {
        if (_timing.CurTime < ent.Comp.NextDispense) return false;
        ent.Comp.NextDispense = _timing.CurTime + ent.Comp.DispenseCooldown;
        Dirty(ent);
        return true;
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
