using System.Linq;
using System.Text;
using Content.Shared._Starlight.Abstract.Extensions;
using Content.Shared._Starlight.Genetics.Genes.Components;
using Content.Shared._Starlight.Genetics.Genes.Prototypes;
using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Content.Shared.FixedPoint;
using Content.Shared.GameTicking;
using Content.Shared.Random.Helpers;
using Content.Shared._Starlight.Genetics.Components;
using Robust.Shared.GameStates;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;
using Timer = Robust.Shared.Timing.Timer;

namespace Content.Shared._Starlight.Genetics.Genes.Systems;

public sealed partial class IndividualGeneSystem : EntitySystem
{
    [Dependency] private MetaDataSystem _meta = null!;
    [Dependency] private IGameTiming _timing = null!;
    [Dependency] private IRobustRandom _random = null!;
    [Dependency] private IPrototypeManager _proto = null!;
    [Dependency] private SharedPvsOverrideSystem _pvsOverride = null!;
    [Dependency] private INetManager _net = null!;

    /// <summary>
    /// Keeps track of genes that were generated this round, associating generated
    /// technical name to DNA sequence to keep things consistent throughout the round.
    /// </summary>
    private readonly Dictionary<string, string> _existingGenes = [];

    /// <summary>
    /// Genes that may have lost their last holder. Each one is checked once its timer runs out, and deleted only if
    /// nothing holds it by then. This keeps unused gene entities from piling up until round restart.
    /// It is the only place gene entities get deleted.
    /// </summary>
    private readonly HashSet<EntityUid> _unparentedGenes = [];

    private const int GarbageCheckInterval = 20;

    [SubscribeLocalEvent]
    private void OnRoundRestartCleanup(RoundRestartCleanupEvent args) => _existingGenes.Clear();

    /// <summary>
    /// Gene entities are shared by many holders and live in no container, so PVS would never send them to clients
    /// on its own. Send them to everyone instead; the override is dropped when the gene is deleted.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnStartup(Entity<IndividualGeneComponent> ent, ref ComponentStartup args) =>
        _pvsOverride.AddGlobalOverride(ent);

    /// <summary>
    /// Starts the cleanup timer for a gene that may no longer be held by anything. Safe to call for a gene that is
    /// still held or already scheduled: the gene is only deleted if, when the timer runs out, no genome, gene sampler
    /// or genetics console lists it.
    /// </summary>
    public void ScheduleCleanup(EntityUid gene)
    {
        // Deletion is server-authoritative; the client just receives it.
        if (_net.IsClient) return;
        // Genes that are already being deleted need no cleanup.
        if (TerminatingOrDeleted(gene)) return;
        if (!_unparentedGenes.Add(gene)) return;

        Timer.Spawn(TimeSpan.FromSeconds(GarbageCheckInterval), () =>
        {
            if (!_unparentedGenes.Remove(gene)) return;
            if (TerminatingOrDeleted(gene)) return;
            if (IsHeld(gene)) return;
            Log.Info(
                $"Genome entity {ToPrettyString(gene)} being cleaned up due to not being held by anything for {GarbageCheckInterval} seconds.");
            QueueDel(gene);
        });
    }

    /// <summary>
    /// Whether the gene is pinned, or listed by any holder. See <see cref="EnumerateHolders"/>.
    /// </summary>
    private bool IsHeld(EntityUid gene) =>
        TryComp<IndividualGeneComponent>(gene, out var comp) && comp.Pinned
        || EnumerateHolders().Any(holder => holder.Genes.Contains(gene));

    /// <summary>
    /// Every genome, gene sampler and genetics console that is not being deleted, along with the genes it lists.
    /// Paused entities are included, since they still hold their genes.
    /// Every system that holds gene references must be listed here, or its genes will get cleaned up.
    /// </summary>
    public IEnumerable<GeneHolder> EnumerateHolders()
    {
        var genomes = AllEntityQuery<GenesComponent>();
        while (genomes.MoveNext(out var uid, out var comp))
        {
            if (!TerminatingOrDeleted(uid))
                yield return new GeneHolder(uid, GeneHolderKind.Genome, comp.Genes);
        }

        var samplers = AllEntityQuery<GeneSamplerComponent>();
        while (samplers.MoveNext(out var uid, out var comp))
        {
            if (!TerminatingOrDeleted(uid))
                yield return new GeneHolder(uid, GeneHolderKind.Sampler, comp.Genes);
        }

        var consoles = AllEntityQuery<GeneticsConsoleComponent>();
        while (consoles.MoveNext(out var uid, out var comp))
        {
            if (!TerminatingOrDeleted(uid))
                yield return new GeneHolder(uid, GeneHolderKind.Console, comp.AllGenes);
        }
    }

    /// <summary>
    /// Pins a gene, so that it is kept even when nothing holds it, or unpins it, so that it gets cleaned up normally.
    /// </summary>
    public void SetPinned(Entity<IndividualGeneComponent> gene, bool pinned)
    {
        gene.Comp.Pinned = pinned;
        if (!pinned)
            ScheduleCleanup(gene);
    }

    /// <summary>
    /// Generates a random number from a Gaussian distribution. Achieved using a Box-Muller transform approximation. Good enough for most purposes. See also: https://stackoverflow.com/questions/218060/random-gaussian-variables
    /// </summary>
    /// <param name="rand">random instance</param>
    /// <param name="mean">The mean of the distribution. Over time, the average of the numbers generated will be the mean.</param>
    /// <param name="stdDev">The standard deviation of the distribution. The higher, the more spread out the values.</param>
    /// <returns></returns>
    private static double RandomGaussian(IRobustRandom rand, double mean, double stdDev)
    {
        var u1 = 1.0 - rand.NextDouble();
        var u2 = 1.0 - rand.NextDouble();
        var randStdNormal = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
        var randNormal = mean + (stdDev * randStdNormal);
        return randNormal;
    }

    /// <summary>
    /// Implementation of the Marsaglia & Tsang method for generating numbers from a gamma distribution.
    /// Adapted from George Marsaglia and Wai Wan Tsang. 2000. A simple method for generating gamma variables. ACM Trans. Math. Softw. 26, 3 (Sept. 2000), 363–372. https://doi.org/10.1145/358407.358414
    /// </summary>
    /// <param name="rand">random instance</param>
    /// <param name="alpha">The shape parameter of the gamma distribution.</param>
    /// <returns></returns>
    public static double RandomGamma(IRobustRandom rand, double alpha)
    {
        if (alpha < 1.0)
        {
            var u = rand.NextDouble();
            return RandomGamma(rand, alpha + 1.0) * Math.Pow(u, 1.0 / alpha);
        }

        while (true)
        {
            var d = alpha - (1.0 / 3.0);
            var c = 1.0 / Math.Sqrt(9.0 * d);

            var x = RandomGaussian(rand, 0.0, 1.0);
            var v1 = 1.0 + (c * x);
            var v = v1 * v1 * v1;
            while (v <= 0.0)
            {
                x = RandomGaussian(rand, 0.0, 1.0);
                v1 = 1.0 + (c * x);
                v = v1 * v1 * v1;
            }

            var u = rand.NextDouble();
            if (u < 1 - (0.0331 * (x * x * x * x)) || Math.Log(u) < (0.5 * x * x) + (d * (1 - v + Math.Log(v))))
                return d * v;
        }
    }

    /// <summary>
    /// Returns a random selection of traits with repetition.
    /// </summary>
    /// <returns>A random selection of traits with repetition.</returns>
    public static IEnumerable<ProtoId<GeneticTraitPrototype>> RandomTraits(IRobustRandom rand, Entity<GenesComponent> entity, int count)
    {
        IEnumerable<ProtoId<GeneticTraitPrototype>> traits = entity.Comp.AvailableTraits;
        for (var i = 0; i < count; i++)
            yield return traits.ElementAt(rand.Next(0, traits.Count()));
    }

    /// <inheritdoc cref="GeneFromSample(SampleGenePrototype)"/>
    public Entity<IndividualGeneComponent>? GeneFromSample(ProtoId<SampleGenePrototype> protoId)
    {
        if (!_proto.TryIndex(protoId, out var proto)) return null;
        return GeneFromSample(proto);
    }

    /// <summary>
    /// Gets the gene for a prototype, creating it if it does not exist. There is only ever one gene per prototype,
    /// shared by everything that has it, so changes made to it during the round apply to all of them.
    /// </summary>
    public Entity<IndividualGeneComponent> GeneFromSample(SampleGenePrototype proto)
    {
        var query = AllEntityQuery<IndividualGeneComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Prototype == proto.ID && !TerminatingOrDeleted(uid) && !EntityManager.IsQueuedForDeletion(uid))
                return (uid, comp);
        }

        var newGene = PredictedSpawn("Gene");
        EnsureComp<IndividualGeneComponent>(newGene, out var individualGene);
        individualGene.Traits = proto.Traits;
        individualGene.TechnicalName = proto.TechnicalName;
        individualGene.Name = proto.Name;
        individualGene.Prototype = proto.ID;
        _meta.SetEntityName(newGene, $"{proto.Name} ({proto.TechnicalName})");
        if (proto.Sequence is not null)
        {
            individualGene.Sequence = proto.Sequence;
            _existingGenes.TryAdd(individualGene.TechnicalName, proto.Sequence);
        }
        else
        {
            var sequence = GetDnaSequence(individualGene.TechnicalName);
            individualGene.Sequence = sequence;
        }
        Dirty(newGene, individualGene);
        return (newGene, individualGene);
    }

    public Entity<IndividualGeneComponent> GenerateGeneFromEntity(Entity<GenesComponent> entity)
    {
        var rand = _random.GetPredictedRandom(_timing, GetNetEntity(entity).Id);

        const double Shape = 0.7;
        var targetSum = 0.5 + (rand.NextDouble() * 1.5);
        var magnitudeBudget = Math.Abs(targetSum) + 6.0 + (rand.NextDouble() * 2.0);
        var p = (magnitudeBudget + targetSum) / 2.0;
        var n = (magnitudeBudget - targetSum) / 2.0;

        var amt = rand.Next(2, 6);

        var protoList = RandomTraits(rand, entity, amt).ToList();
        var positiveList = Enumerable.Range(0, amt).Select(_ => RandomGamma(rand, Shape)).ToList();
        var positiveListSum = positiveList.Sum();
        positiveList = [.. positiveList.Select(x => x * p / positiveListSum)];
        var negativeList = Enumerable.Range(0, amt).Select(_ => RandomGamma(rand, Shape)).ToList();
        var negativeListSum = negativeList.Sum();
        negativeList = [.. negativeList.Select(x => x * n / negativeListSum)];

        TraitDict traitDict = new();

        for (var i = 0; i < amt; i++)
        {
            // Traits are picked with repetition, so repeats have to add up for the gene to reach its target sum.
            FixedPoint2 value = positiveList[i] - negativeList[i];
            traitDict.Traits[protoList[i]] = traitDict.Traits.GetValueOrDefault(protoList[i]) + value;
        }

        var gene = GenerateGene(rand);
        gene.Comp.Traits = traitDict;
        _meta.SetEntityName(gene, gene.Comp.TechnicalName);
        Dirty(gene);

        return gene;
    }

    /// <param name="rand">
    /// Must be seeded per entity, not just per tick: several slimes can generate genes in the same tick.
    /// </param>
    private Entity<IndividualGeneComponent> GenerateGene(IRobustRandom rand)
    {
        // Technical names identify genes (see IsIdentical), so never reuse one within a round.
        string technicalName;
        do technicalName = GenerateTechnicalName(rand);
        while (_existingGenes.ContainsKey(technicalName));

        var newGene = PredictedSpawn("Gene");
        EnsureComp<IndividualGeneComponent>(newGene, out var individualGene);
        individualGene.TechnicalName = technicalName;
        individualGene.Sequence = GetDnaSequence(technicalName);

        return (newGene, individualGene);
    }

    /// <summary>
    /// Creates a gene with exactly the given contents, as opposed to a random one or one from a prototype.
    /// Nothing holds the new gene yet.
    /// </summary>
    /// <param name="technicalName">Must not be taken, see <see cref="IsTechnicalNameTaken"/>. Random if null.</param>
    /// <param name="name">The informal name, if any.</param>
    /// <param name="sequence">The DNA sequence. Random if null.</param>
    /// <param name="traits">The traits, which are copied.</param>
    public Entity<IndividualGeneComponent> CreateGene(string? technicalName, string? name, string? sequence, TraitDict traits)
    {
        if (technicalName is null)
        {
            do technicalName = GenerateTechnicalName(_random);
            while (IsTechnicalNameTaken(technicalName));
        }

        // Reserves the technical name for the rest of the round.
        if (sequence is not null)
            _existingGenes.TryAdd(technicalName, sequence);

        var gene = PredictedSpawn("Gene");
        var comp = EnsureComp<IndividualGeneComponent>(gene);
        comp.TechnicalName = technicalName;
        SetContents((gene, comp), name, sequence, traits);
        return (gene, comp);
    }

    /// <summary>
    /// Replaces everything about a gene except its technical name. This does not update the entities that have the gene
    /// in their genome; use <see cref="GenesSystem.ModifyGene"/> for that.
    /// </summary>
    /// <param name="gene">The gene.</param>
    /// <param name="name">The informal name, if any.</param>
    /// <param name="sequence">The DNA sequence. If null, the one recorded for the technical name.</param>
    /// <param name="traits">The traits, which are copied.</param>
    public void SetContents(Entity<IndividualGeneComponent> gene, string? name, string? sequence, TraitDict traits)
    {
        gene.Comp.Name = name;
        gene.Comp.Sequence = sequence ?? GetDnaSequence(gene.Comp.TechnicalName);
        // Always a new dictionary: a gene made from a prototype shares the prototype's until now.
        gene.Comp.Traits = TraitDict.Add(traits);
        _meta.SetEntityName(gene, name is null ? gene.Comp.TechnicalName : $"{name} ({gene.Comp.TechnicalName})");
        Dirty(gene);
    }

    /// <summary>
    /// Whether a technical name is used by a gene from this round, or reserved by a gene prototype.
    /// </summary>
    public bool IsTechnicalNameTaken(string technicalName) =>
        _existingGenes.ContainsKey(technicalName)
        || _proto.EnumeratePrototypes<SampleGenePrototype>().Any(proto => proto.TechnicalName == technicalName);

    private static string GenerateTechnicalName(IRobustRandom rand)
    {
        // This is an overly fancy way to generate technical-looking names. But meh.
        string[] uppercaseAlphabet = ["A", "C", "G", "T", "R", "Q", "M", "P"];
        string[] lowercaseAlphabet = ["u", "v", "m", "n", "p", "w", "a", "k"];

        StringBuilder technicalName = new();
        var limit = rand.Next(0, 4);
        for (var i = 0; i < limit; i++)
            technicalName.Append(uppercaseAlphabet[rand.Next(uppercaseAlphabet.Length)]);
        limit = rand.Next(0, 5);
        for (var i = 0; i < limit; i++)
            technicalName.Append(lowercaseAlphabet[rand.Next(lowercaseAlphabet.Length)]);
        limit = rand.Next(1, 4);
        for (var i = 0; i < limit; i++)
            technicalName.Append(uppercaseAlphabet[rand.Next(uppercaseAlphabet.Length)]);
        technicalName.Append(rand.Next(1, 9));

        return technicalName.ToString();
    }

    public string GetDnaSequence(string techName)
    {
        if (_existingGenes.TryGetValue(techName, out var existing))
            return existing;

        var rand = _random.GetPredictedRandom(_timing, SharedRandomExtensions.HashCodeCombine(techName.Select(c => (int) c).ToArray()));

        char[] bases = ['A', 'T', 'C', 'G'];
        var length = 16;

        // Rare chance to generate with a longer or shorter sequence, for funsies!
        if (rand.NextDouble() < 0.08)
        {
            var sign = rand.Next(2) == 0 ? 1 : -1;
            length += sign * rand.Next(1, 9);
        }

        var builder = new StringBuilder();
        for (var i = 0; i < length; i++)
            builder.Append(bases[rand.Next(bases.Length)]);

        var sequence = builder.ToString();

        _existingGenes.Add(techName, sequence);
        return sequence;
    }

    // Technically doesn't check if they're truly identical, just checks if the tech names are since those are generated once.
    public bool IsIdentical(Entity<IndividualGeneComponent> ent1, Entity<IndividualGeneComponent> ent2) =>
        ent1.Comp.TechnicalName == ent2.Comp.TechnicalName;
}

/// <summary>
/// Something that lists genes. <paramref name="Genes"/> is the holder's own set, so do not modify it.
/// </summary>
public readonly record struct GeneHolder(EntityUid Uid, GeneHolderKind Kind, HashSet<EntityUid> Genes);

[Serializable, NetSerializable]
public enum GeneHolderKind : byte
{
    Genome,
    Sampler,
    Console,
}
