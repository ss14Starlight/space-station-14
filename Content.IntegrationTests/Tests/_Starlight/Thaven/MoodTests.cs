using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._Starlight.Thaven;
using Content.Shared.Dataset;
using Content.Shared._Starlight.Thaven;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Starlight.Thaven;

[TestFixture, TestOf(typeof(ThavenMoodPrototype))]
public sealed class ThavenMoodTests : GameTest
{
    [TestPrototypes]
    const string PROTOTYPES = @"
- type: dataset
  id: ThreeValueSet
  values:
    - One
    - Two
    - Three
- type: thavenMood
  id: DuplicateTest
  moodName: DuplicateTest
  moodDesc: DuplicateTest
  allowDuplicateMoodVars: false
  moodVars:
    a: ThreeValueSet
    b: ThreeValueSet
    c: ThreeValueSet
- type: thavenMood
  id: DuplicateOverlapTest
  moodName: DuplicateOverlapTest
  moodDesc: DuplicateOverlapTest
  allowDuplicateMoodVars: false
  moodVars:
    a: ThreeValueSet
    b: ThreeValueSet
    c: ThreeValueSet
    d: ThreeValueSet
    e: ThreeValueSet
";

    const string DATASETPROTO = "ThreeValueSet";

    [Test]
    [Repeat(10)]
    public async Task TestDuplicatePrevention()
    {
        var pair = Pair;
        var server = pair.Server;
        await server.WaitIdleAsync();

        var entMan = server.ResolveDependency<IEntityManager>();
        var thavenSystem = entMan.System<ThavenMoodsSystem>();
        var protoMan = server.ResolveDependency<IPrototypeManager>();

        const string MOODPROTO = "DuplicateTest";
        var dataset = protoMan.Index<DatasetPrototype>(DATASETPROTO);
        var moodProto = protoMan.Index<ThavenMoodPrototype>(MOODPROTO);

        var datasetSet = dataset.Values.ToHashSet();
        var mood = thavenSystem.RollMood(moodProto);
        var moodVarSet = mood.MoodVars.Values.ToHashSet();

        Assert.That(moodVarSet, Is.EquivalentTo(datasetSet));
    }

    [Test]
    [Repeat(10)]
    public async Task TestDuplicateOverlap()
    {
        var pair = Pair;
        var server = pair.Server;

        var entMan = server.ResolveDependency<IEntityManager>();
        var thavenSystem = entMan.System<ThavenMoodsSystem>();
        var protoMan = server.ResolveDependency<IPrototypeManager>();

        const string MOODPROTO = "DuplicateOverlapTest";
        var dataset = protoMan.Index<DatasetPrototype>(DATASETPROTO);
        var moodProto = protoMan.Index<ThavenMoodPrototype>(MOODPROTO);

        var datasetSet = dataset.Values.ToHashSet();
        var mood = thavenSystem.RollMood(moodProto);
        var moodVarSet = mood.MoodVars.Values.ToHashSet();

        Assert.That(moodVarSet, Is.EquivalentTo(datasetSet));
    }

    [Test]
    public async Task TestRollDoesNotShareStateWithPrototype()
    {
        var pair = Pair;
        var server = pair.Server;

        var entMan = server.ResolveDependency<IEntityManager>();
        var thavenSystem = entMan.System<ThavenMoodsSystem>();
        var protoMan = server.ResolveDependency<IPrototypeManager>();

        const string MOODPROTO = "DuplicateTest";
        var moodProto = protoMan.Index<ThavenMoodPrototype>(MOODPROTO);

        var first = thavenSystem.RollMood(moodProto);
        var second = thavenSystem.RollMood(moodProto);

        Assert.Multiple(() =>
        {
            Assert.That(first.ProtoId?.Id, Is.EqualTo(MOODPROTO));
            Assert.That(first.MoodVars, Is.Not.SameAs(second.MoodVars));
            Assert.That(first.Conflicts, Is.Not.SameAs(moodProto.Conflicts));
            Assert.That(first.MoodVars, Has.Count.EqualTo(moodProto.MoodVarDatasets.Count));
            Assert.That(second.MoodVars, Has.Count.EqualTo(moodProto.MoodVarDatasets.Count));
        });
    }
}
