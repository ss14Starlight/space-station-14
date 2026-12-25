using System.Linq;
using Content.Server.Administration;
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Server.EUI;
using Content.Shared._Starlight.Genetics;
using Content.Shared._Starlight.Genetics.Admin;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Systems;
using Content.Shared.Administration;
using Content.Shared.Database;
using Content.Shared.Eui;
using Robust.Shared.Prototypes;

namespace Content.Server._Starlight.Genetics.Admin;

/// <summary>
/// Lets admins create and change genes, see what uses them, and change the genomes of entities.
/// </summary>
public sealed partial class GeneticsAdminEui : BaseEui
{
    public const AdminFlags RequiredFlag = AdminFlags.Debug;

    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IAdminManager _admin = default!;
    [Dependency] private IEntityManager _ent = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private readonly GenesSystem _genes;
    private readonly IndividualGeneSystem _individualGene;
    private readonly EntityUid? _initialGenome;

    /// <param name="initialGenome">The entity whose genome to show first, if any.</param>
    public GeneticsAdminEui(EntityUid? initialGenome = null)
    {
        IoCManager.InjectDependencies(this);
        _genes = _ent.System<GenesSystem>();
        _individualGene = _ent.System<IndividualGeneSystem>();
        _initialGenome = initialGenome;
    }

    public override void Opened()
    {
        base.Opened();
        _admin.OnPermsChanged += OnPermsChanged;
        StateDirty();
    }

    public override void Closed()
    {
        base.Closed();
        _admin.OnPermsChanged -= OnPermsChanged;
    }

    private void OnPermsChanged(AdminPermsChangedEventArgs args)
    {
        if (args.Player == Player && !IsAllowed())
            Close();
    }

    private bool IsAllowed() => _admin.HasAdminFlag(Player, RequiredFlag);

    public override EuiStateBase GetNewState()
    {
        var genes = new List<GeneticsAdminGene>();
        var query = _ent.AllEntityQueryEnumerator<IndividualGeneComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!Exists(uid)) continue;
            genes.Add(new GeneticsAdminGene(_ent.GetNetEntity(uid), comp.TechnicalName, comp.Name, comp.Sequence,
                TraitDict.Add(comp.Traits), comp.Pinned));
        }

        var holders = new List<GeneticsAdminHolder>();
        foreach (var holder in _individualGene.EnumerateHolders())
        {
            holders.Add(new GeneticsAdminHolder(
                _ent.GetNetEntity(holder.Uid),
                _ent.GetComponent<MetaDataComponent>(holder.Uid).EntityName,
                holder.Kind,
                holder.Genes.Where(Exists).Select(gene => _ent.GetNetEntity(gene)).ToHashSet(),
                holder.Kind == GeneHolderKind.Genome
                    ? _ent.GetComponent<GenesComponent>(holder.Uid).Classes.ToHashSet()
                    : []));
        }

        return new GeneticsAdminEuiState(genes, holders,
            _initialGenome is { } initial && Exists(initial) ? _ent.GetNetEntity(initial) : null);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        if (IsShutDown || !IsAllowed()) return;

        switch (msg)
        {
            case GeneticsAdminRefreshMessage:
                StateDirty();
                break;
            case GeneticsAdminSaveGeneMessage save:
                Respond(SaveGene(save));
                break;
            case GeneticsAdminPinGeneMessage pin:
                Respond(PinGene(pin));
                break;
            case GeneticsAdminSetGenomeMessage set:
                Respond(SetGenome(set));
                break;
        }
    }

    /// <summary>
    /// Sends the outcome of an action along with the new state. Also done on failure, since the usual cause is that
    /// the client's state is out of date.
    /// </summary>
    private void Respond(GeneticsAdminResultMessage result)
    {
        SendMessage(result);
        StateDirty();
    }

    private GeneticsAdminResultMessage SaveGene(GeneticsAdminSaveGeneMessage msg)
    {
        var name = string.IsNullOrWhiteSpace(msg.Name) ? null : msg.Name.Trim();
        if (name?.Length > IndividualGeneComponent.MaxNameLength)
            return Failure("genetics-admin-result-name-too-long", ("max", IndividualGeneComponent.MaxNameLength));

        if (msg.Sequence is not null && !GeneticsAdminLimits.IsValidSequence(msg.Sequence))
            return Failure("genetics-admin-result-bad-sequence", ("max", GeneticsAdminLimits.MaxSequenceLength));

        foreach (var (trait, strength) in msg.Traits.Traits)
        {
            if (!_proto.HasIndex(trait))
                return Failure("genetics-admin-result-unknown-trait", ("trait", trait.Id));
            if (!GeneticsAdminLimits.IsValidStrength(strength))
                return Failure("genetics-admin-result-bad-strength", ("max", GeneticsAdminLimits.MaxStrength));
        }

        return msg.Gene is { } gene
            ? ModifyGene(gene, name, msg.Sequence, msg.Traits)
            : CreateGene(msg.TechnicalName, name, msg.Sequence, msg.Traits);
    }

    private GeneticsAdminResultMessage CreateGene(string? technicalName, string? name, string? sequence, TraitDict traits)
    {
        if (technicalName is not null)
        {
            if (!GeneticsAdminLimits.IsValidTechnicalName(technicalName))
                return Failure("genetics-admin-result-bad-technical-name", ("max", GeneticsAdminLimits.MaxTechnicalNameLength));
            if (_individualGene.IsTechnicalNameTaken(technicalName))
                return Failure("genetics-admin-result-technical-name-taken", ("name", technicalName));
        }

        var gene = _individualGene.CreateGene(technicalName, name, sequence, traits);
        // Nothing uses the gene yet, so it would otherwise get cleaned up.
        _individualGene.SetPinned(gene, true);

        _adminLog.Add(LogType.AdminCommands, LogImpact.Medium,
            $"{Player:actor} created gene {_ent.ToPrettyString(gene):subject} with traits {Describe(traits)}");
        return new GeneticsAdminResultMessage(
            Loc.GetString("genetics-admin-result-created", ("gene", gene.Comp.TechnicalName)),
            true,
            savedGene: _ent.GetNetEntity(gene));
    }

    private GeneticsAdminResultMessage ModifyGene(NetEntity target, string? name, string? sequence, TraitDict traits)
    {
        if (!TryGetGene(target, out var gene))
            return Failure("genetics-admin-result-gene-gone");

        var oldTraits = Describe(gene.Comp.Traits);
        _genes.ModifyGene(gene, name, sequence, traits);

        _adminLog.Add(LogType.AdminCommands, LogImpact.Medium,
            $"{Player:actor} changed gene {_ent.ToPrettyString(gene):subject} from traits {oldTraits} to {Describe(traits)}");
        return new GeneticsAdminResultMessage(
            Loc.GetString("genetics-admin-result-modified", ("gene", gene.Comp.TechnicalName)),
            true,
            savedGene: target);
    }

    private GeneticsAdminResultMessage PinGene(GeneticsAdminPinGeneMessage msg)
    {
        if (!TryGetGene(msg.Gene, out var gene))
            return Failure("genetics-admin-result-gene-gone");

        _individualGene.SetPinned(gene, msg.Pinned);
        return new GeneticsAdminResultMessage(
            Loc.GetString(msg.Pinned ? "genetics-admin-result-pinned" : "genetics-admin-result-unpinned",
                ("gene", gene.Comp.TechnicalName)),
            true);
    }

    private GeneticsAdminResultMessage SetGenome(GeneticsAdminSetGenomeMessage msg)
    {
        if (!_ent.TryGetEntity(msg.Target, out var target)
            || !Exists(target.Value)
            || !_ent.TryGetComponent<GenesComponent>(target, out var genome))
            return Failure("genetics-admin-result-genome-gone");

        // All or nothing, so that the admin never gets a different genome than the one they were shown.
        var genes = new HashSet<EntityUid>();
        foreach (var netGene in msg.Genes)
        {
            if (!TryGetGene(netGene, out var gene))
                return Failure("genetics-admin-result-genome-gene-gone");
            genes.Add(gene);
        }

        _genes.SetGenes((target.Value, genome), genes);
        _genes.UpdateTraits((target.Value, genome));

        var names = string.Join(", ", genes.Select(gene => _ent.GetComponent<IndividualGeneComponent>(gene).TechnicalName));
        _adminLog.Add(LogType.AdminCommands, LogImpact.Medium,
            $"{Player:actor} set the genome of {_ent.ToPrettyString(target.Value):subject} to [{names}]");
        return new GeneticsAdminResultMessage(
            Loc.GetString("genetics-admin-result-genome-set",
                ("target", _ent.GetComponent<MetaDataComponent>(target.Value).EntityName),
                ("count", genes.Count)),
            true,
            setGenome: msg.Target);
    }

    private bool Exists(EntityUid uid) => _ent.EntityExists(uid) && !_ent.IsQueuedForDeletion(uid);

    private bool TryGetGene(NetEntity netEntity, out Entity<IndividualGeneComponent> gene)
    {
        gene = default;
        if (!_ent.TryGetEntity(netEntity, out var uid)
            || !Exists(uid.Value)
            || !_ent.TryGetComponent<IndividualGeneComponent>(uid, out var comp))
            return false;

        gene = (uid.Value, comp);
        return true;
    }

    private static string Describe(TraitDict traits) =>
        $"[{string.Join(", ", traits.Traits.Select(kv => $"{kv.Key.Id}: {kv.Value}"))}]";

    private static GeneticsAdminResultMessage Failure(string message, params (string, object)[] args) =>
        new(Loc.GetString(message, args), false);
}
