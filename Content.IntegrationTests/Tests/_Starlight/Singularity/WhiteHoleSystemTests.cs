using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._Starlight.Singularity.EntitySystems;
using Content.Shared._Starlight.Singularity.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Starlight.Singularity;

[TestFixture, TestOf(typeof(WhiteHoleSystem))]
public sealed class WhiteHoleSystemTests : GameTest
{
    [Test]
    public async Task SingularityAndWhiteHoleAreDeletedOnContact()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();
        EntityUid singularity = default;

        await server.WaitAssertion(() =>
        {
            singularity = server.EntMan.Spawn("Singularity", new MapCoordinates(Vector2.Zero, map.MapId));
        });

        await Pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(server.EntMan.Deleted(singularity), Is.True);

            var linkedWhiteHoleExists = false;
            var query = server.EntMan.EntityQueryEnumerator<WhiteHoleComponent>();
            while (query.MoveNext(out _, out var whiteHole))
            {
                if (whiteHole.LinkedSingularity == singularity)
                    linkedWhiteHoleExists = true;
            }

            Assert.That(linkedWhiteHoleExists, Is.False);
        });
    }
}
