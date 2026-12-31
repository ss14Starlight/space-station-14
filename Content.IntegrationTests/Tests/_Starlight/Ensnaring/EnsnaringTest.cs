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
    public async Task DeletingSnareFreesTarget() =>
        await Server.WaitAssertion(() =>
        {
            var snare = SEntMan.SpawnAtPosition("ShadekinDarkNet", SEntMan.GetCoordinates(PlayerCoords));
            var ensnaring = SEntMan.GetComponent<EnsnaringComponent>(snare);
            var ensnareable = SEntMan.GetComponent<EnsnareableComponent>(SPlayer);
            var walkSpeed = ensnareable.WalkSpeed;
            var sprintSpeed = ensnareable.SprintSpeed;
            var system = Server.System<SharedEnsnareableSystem>();

            Assert.That(system.TryEnsnare(SPlayer, snare, ensnaring), Is.True);
            Assert.That(system.IsEnsnared(SPlayer), Is.True);

            SEntMan.DeleteEntity(snare);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(system.IsEnsnared(SPlayer), Is.False);
                Assert.That(ensnareable.WalkSpeed, Is.EqualTo(walkSpeed).Within(0.001f));
                Assert.That(ensnareable.SprintSpeed, Is.EqualTo(sprintSpeed).Within(0.001f));
            }
        });

    [Test]
    public async Task DeletingBolaProjectileKeepsReplacementSnare() =>
        await Server.WaitAssertion(() =>
        {
            var projectile = SEntMan.SpawnAtPosition("BulletGrenadeBola", SEntMan.GetCoordinates(PlayerCoords));
            var ensnaring = SEntMan.GetComponent<EnsnaringComponent>(projectile);
            var target = SEntMan.GetComponent<EnsnareableComponent>(SPlayer);
            var walkSpeed = target.WalkSpeed;
            var system = Server.System<SharedEnsnareableSystem>();

            Assert.That(system.TryEnsnare(SPlayer, projectile, ensnaring), Is.True);
            SEntMan.DeleteEntity(projectile);

            Assert.That(system.IsEnsnared(SPlayer), Is.True);
            Assert.That(target.WalkSpeed, Is.LessThan(walkSpeed));
            system.ForceFreeAll(SPlayer);
            Assert.That(system.IsEnsnared(SPlayer), Is.False);
            Assert.That(target.WalkSpeed, Is.EqualTo(walkSpeed).Within(0.001f));
        });
}
