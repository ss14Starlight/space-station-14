using System;
using System.Collections.Generic;
using Content.Shared._Starlight.Genetics;
using Content.Shared._Starlight.Genetics.GeneticTraits.Prototypes;
using Content.Shared.FixedPoint;
using NUnit.Framework;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.Tests._Starlight.Genetics;

[TestFixture, TestOf(typeof(GeneticColor))]
public sealed class GeneticColorTest
{
    private static TraitDict Dict(params (string Id, float Value)[] traits)
    {
        var dict = new Dictionary<ProtoId<GeneticTraitPrototype>, FixedPoint2>();
        foreach (var (id, value) in traits)
            dict[id] = FixedPoint2.New(value);
        return new TraitDict(dict);
    }

    private static float Hue(Color c) => Color.ToHsv(c).X;

    private static float HueDistance(Color a, Color b)
    {
        var d = MathF.Abs(Hue(a) - Hue(b));
        return MathF.Min(d, 1f - d);
    }

    [Test]
    public void Deterministic()
    {
        var a = GeneticColor.FromTraits(Dict(("SteelSpawnSlow", 0.7f), ("MonkeyCubeSpawn", 1f)));
        var b = GeneticColor.FromTraits(Dict(("SteelSpawnSlow", 0.7f), ("MonkeyCubeSpawn", 1f)));
        Assert.That(a, Is.EqualTo(b));
    }

    [Test]
    public void OrderIndependent()
    {
        var a = GeneticColor.FromTraits(Dict(("SteelSpawnSlow", 0.7f), ("MonkeyCubeSpawn", 1f)));
        var b = GeneticColor.FromTraits(Dict(("MonkeyCubeSpawn", 1f), ("SteelSpawnSlow", 0.7f)));
        Assert.That(a, Is.EqualTo(b));
    }

    [Test]
    public void SimilarGenomesAreSimilarButDistinct()
    {
        var a = GeneticColor.FromTraits(Dict(("MonkeyCubeSpawn", 1f), ("SteelSpawnSlow", 0.7f)));
        var b = GeneticColor.FromTraits(Dict(("MonkeyCubeSpawn", 1f), ("SteelSpawnSlow", 0.8f)));
        Assert.That(a, Is.Not.EqualTo(b));
        Assert.That(HueDistance(a, b), Is.LessThan(0.1f));
    }

    [Test]
    public void HueOverrideIsRespected()
    {
        // Saturation is never zero, so hue is well-defined; jitter keeps it within a few percent.
        var c = GeneticColor.FromTraits(Dict(("Anything", 2f)), _ => 0.5f);
        Assert.That(HueDistance(c, Color.FromHsv(new System.Numerics.Vector4(0.5f, 1f, 1f, 1f))), Is.LessThan(0.05f));
    }

    [Test]
    public void EmptyGenomeUsesFallback()
    {
        Assert.That(GeneticColor.FromTraits(new TraitDict()), Is.EqualTo(GeneticColor.EmptyGenomeColor));
    }
}
