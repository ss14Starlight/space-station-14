#nullable enable

using Content.IntegrationTests.Tests.Interaction;
using Content.Shared.Ensnaring;
using Content.Shared.Ensnaring.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Starlight.Ensnaring;

public sealed class EnsnaringTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [Test]
    public async Task DeletingSnareFreesTarget()
    {
        await Server.WaitAssertion(() =>
        {
            var snare = SEntMan.SpawnEntity("ShadekinDarkNet", SEntMan.GetCoordinates(PlayerCoords));
            var ensnaring = SEntMan.GetComponent<EnsnaringComponent>(snare);
            var ensnareable = SEntMan.GetComponent<EnsnareableComponent>(SPlayer);
            var walkSpeed = ensnareable.WalkSpeed;

            Assert.That(Server.System<SharedEnsnareableSystem>().TryEnsnare(SPlayer, snare, ensnaring), Is.True);
            Assert.That(ensnareable.Container.Contains(snare), Is.True);

            SEntMan.DeleteEntity(snare);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(ensnareable.IsEnsnared, Is.False);
                Assert.That(ensnareable.WalkSpeed, Is.EqualTo(walkSpeed).Within(0.001f));
            }
        });
    }
}
