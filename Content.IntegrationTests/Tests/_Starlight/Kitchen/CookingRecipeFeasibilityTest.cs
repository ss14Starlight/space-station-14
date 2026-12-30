#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.Kitchen.EntitySystems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Kitchen;
using Content.Shared.Stacks;
using Content.Shared.UserInterface;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Starlight.Kitchen;

/// <summary>
/// Checks cooking recipe loading, ingredient capacity, and recipe matching against real appliances.
/// Does not simulate chemical reactions, cooking, or ingredient availability during a round.
/// </summary>
[TestFixture]
public sealed class CookingRecipeFeasibilityTest : GameTest
{
    private EntityCoordinates _coordinates;

    [Test]
    public async Task EveryCookingRecipeCanBeLoadedAndMatched()
    {
        var map = await Pair.CreateTestMap();
        _coordinates = map.GridCoords;
        await Server.WaitAssertion(() =>
        {
            var prototypes = SProtoMan.EnumeratePrototypes<EntityPrototype>()
                .Where(p => !p.Abstract && !Pair.IsTestPrototype(p))
                .OrderBy(p => p.ID)
                .ToArray();
            var appliances = prototypes
                .Where(p => p.TryComp<CookingDeviceComponent>(out _, SEntMan.ComponentFactory))
                .ToArray();
            var solutions = SEntMan.System<SharedSolutionContainerSystem>();
            var containers = SEntMan.System<SharedContainerSystem>();
            var carriers = new List<(EntityUid Uid, FixedPoint2 Volume)>();

            try
            {
                foreach (var prototype in prototypes)
                {
                    if (!prototype.TryComp<ItemComponent>(out _, SEntMan.ComponentFactory) ||
                        !prototype.TryComp<DrainableSolutionComponent>(out _, SEntMan.ComponentFactory) ||
                        !prototype.TryComp<RefillableSolutionComponent>(out _, SEntMan.ComponentFactory))
                        continue;

                    var uid = SSpawnAtPosition(prototype.ID, _coordinates);
                    if (solutions.TryGetDrainableSolution(uid, out _, out var solution) && solution.MaxVolume > 0)
                        carriers.Add((uid, solution.MaxVolume));
                    else
                        SDeleteNow(uid);
                }

                var recipes = SProtoMan.EnumeratePrototypes<FoodRecipePrototype>()
                    .Where(p => !Pair.IsTestPrototype(p)).OrderBy(p => p.ID).ToArray();
                Assert.That(recipes, Is.Not.Empty);
                Assert.That(appliances, Is.Not.Empty);

                using (Assert.EnterMultipleScope())
                {
                    foreach (var recipe in recipes)
                    {
                        var failures = new List<string>();
                        var feasible = false;
                        foreach (var prototype in appliances)
                        {
                            prototype.TryComp<CookingDeviceComponent>(out var device, SEntMan.ComponentFactory);
                            if (device!.DeviceType != recipe.DeviceType)
                                continue;

                            var failure = CheckAppliance(prototype, recipe, carriers, containers, solutions);
                            if (failure == null)
                            {
                                feasible = true;
                                break;
                            }

                            failures.Add($"{prototype.ID}: {failure}");
                        }

                        Assert.That(feasible, Is.True,
                            $"Recipe {recipe.ID} -> {recipe.Result} cannot be loaded and matched. " +
                            (failures.Count == 0
                                ? $"No {recipe.DeviceType} appliance exists."
                                : string.Join("; ", failures)));
                    }
                }
            }
            finally
            {
                foreach (var (carrierUid, _) in carriers)
                    SDeleteNow(carrierUid);
                SDeleteNow(map.MapUid);
            }
        });
    }

    [Test]
    public async Task BeehiveUnmatchedHoneydropRecoversAfterConfiguredTime()
    {
        var map = await Pair.CreateTestMap();
        _coordinates = map.GridCoords;
        EntityUid? deviceUid = null;
        EntityUid? honeydropUid = null;
        try
        {
            await Server.WaitAssertion(() =>
            {
                var device = SEntity<CookingDeviceComponent>(SSpawnAtPosition("StructureApiary", _coordinates));
                deviceUid = device.Owner;
                honeydropUid = SSpawnAtPosition("Honeydrop", _coordinates);

                Assert.That(STryComp<ActivatableUIComponent>(device.Owner, out _), Is.False);
                Assert.That(SEntMan.System<SharedContainerSystem>().Insert(honeydropUid.Value, device.Comp.Storage), Is.True);
            });

            await Pair.RunTicksSync(10);
            await Server.WaitAssertion(() =>
            {
                var activate = new ActivateInWorldEvent(deviceUid!.Value, deviceUid!.Value, true);
                SEntMan.EventBus.RaiseLocalEvent(deviceUid!.Value, activate);

                Assert.That(activate.Handled, Is.True);
                Assert.That(STryComp<ActiveCookingDeviceComponent>(deviceUid!.Value, out _), Is.True);
            });

            await Pair.RunTicksSync(305);
            await Server.WaitAssertion(() =>
                Assert.That(STryComp<ActiveCookingDeviceComponent>(deviceUid!.Value, out _), Is.False));
        }
        finally
        {
            await Server.WaitAssertion(() =>
            {
                if (honeydropUid.HasValue)
                    SDeleteNow(honeydropUid.Value);
                if (deviceUid.HasValue)
                    SDeleteNow(deviceUid.Value);
                SDeleteNow(map.MapUid);
            });
        }
    }

    [Test]
    public async Task BeehiveCompleteRoyalRecipeProducesExactOutputAndConsumesIngredients()
        {
            var map = await Pair.CreateTestMap();
            _coordinates = map.GridCoords;
            EntityUid? deviceUid = null;
            EntityUid? honeydropUid = null;
            EntityUid? carrierUid = null;
            EntityUid? outputUid = null;
            try
            {
                await Server.WaitAssertion(() =>
                {
                    var device = SEntity<CookingDeviceComponent>(SSpawnAtPosition("StructureApiary", _coordinates));
                    deviceUid = device.Owner;
                    honeydropUid = SSpawnAtPosition("Honeydrop", _coordinates);
                    carrierUid = SSpawnAtPosition("DrinkWaterBottleEmpty", _coordinates);

                    var solutions = SEntMan.System<SharedSolutionContainerSystem>();
                    Assert.That(solutions.TryGetDrainableSolution(carrierUid.Value, out var carrierSolutionEntity, out _), Is.True);
                    Assert.That(solutions.TryAddReagent(
                        carrierSolutionEntity!.Value,
                        "Acrileni",
                        FixedPoint2.New(5),
                        out var acrileniAccepted), Is.True);
                    Assert.That(acrileniAccepted, Is.EqualTo(FixedPoint2.New(5)));
                    Assert.That(solutions.TryAddReagent(
                        carrierSolutionEntity.Value,
                        "Bicaridine",
                        FixedPoint2.New(5),
                        out var bicaridineAccepted), Is.True);
                    Assert.That(bicaridineAccepted, Is.EqualTo(FixedPoint2.New(5)));

                    var containers = SEntMan.System<SharedContainerSystem>();
                    Assert.That(containers.Insert(honeydropUid.Value, device.Comp.Storage), Is.True);
                    Assert.That(containers.Insert(carrierUid.Value, device.Comp.Storage), Is.True);
                });

                await Pair.RunTicksSync(10);
                await Server.WaitAssertion(() =>
                {
                    var activate = new ActivateInWorldEvent(deviceUid!.Value, deviceUid!.Value, true);
                    SEntMan.EventBus.RaiseLocalEvent(deviceUid!.Value, activate);

                    Assert.That(activate.Handled, Is.True);
                    Assert.That(STryComp<ActiveCookingDeviceComponent>(deviceUid!.Value, out _), Is.True);
                });

                await Pair.RunTicksSync(305);
                await Server.WaitAssertion(() =>
                {
                    Assert.That(STryComp<ActiveCookingDeviceComponent>(deviceUid!.Value, out _), Is.False);
                    Assert.That(SEntMan.EntityExists(honeydropUid!.Value), Is.False);
                    Assert.That(SEntMan.EntityExists(carrierUid!.Value), Is.True);

                    var query = SEntMan.AllEntityQueryEnumerator<MetaDataComponent>();
                    while (query.MoveNext(out var uid, out var metadata))
                    {
                        if (metadata.EntityPrototype?.ID == "AcrileniHoneydrop")
                            outputUid = uid;
                    }

                    Assert.That(outputUid, Is.Not.Null);
                    var solutions = SEntMan.System<SharedSolutionContainerSystem>();
                    Assert.That(solutions.TryGetSolution(outputUid!.Value, "food", out _, out var outputSolution), Is.True);
                    Assert.That(outputSolution!.Contents.Count, Is.EqualTo(3));
                    Assert.That(outputSolution.Volume, Is.EqualTo(FixedPoint2.New(25)));
                    Assert.That(outputSolution.GetTotalPrototypeQuantity("Honey"), Is.EqualTo(FixedPoint2.New(5)));
                    Assert.That(outputSolution.GetTotalPrototypeQuantity("ToughHoneydropBicaridine"), Is.EqualTo(FixedPoint2.New(15)));
                    Assert.That(outputSolution.GetTotalPrototypeQuantity("Acrileni"), Is.EqualTo(FixedPoint2.New(5)));
                    Assert.That(outputSolution.GetTotalPrototypeQuantity("Bicaridine"), Is.EqualTo(FixedPoint2.Zero));

                    Assert.That(solutions.TryGetDrainableSolution(carrierUid!.Value, out _, out var carrierSolution), Is.True);
                    Assert.That(carrierSolution!.GetTotalPrototypeQuantity("Acrileni"), Is.EqualTo(FixedPoint2.Zero));
                    Assert.That(carrierSolution.GetTotalPrototypeQuantity("Bicaridine"), Is.EqualTo(FixedPoint2.Zero));
                });
            }
            finally
            {
                await Server.WaitAssertion(() =>
                {
                    if (honeydropUid.HasValue && SEntMan.EntityExists(honeydropUid.Value))
                        SDeleteNow(honeydropUid.Value);
                    if (carrierUid.HasValue && SEntMan.EntityExists(carrierUid.Value))
                        SDeleteNow(carrierUid.Value);
                    if (outputUid.HasValue && SEntMan.EntityExists(outputUid.Value))
                        SDeleteNow(outputUid.Value);
                    if (deviceUid.HasValue && SEntMan.EntityExists(deviceUid.Value))
                        SDeleteNow(deviceUid.Value);
                    SDeleteNow(map.MapUid);
                });
            }
        }

    private string? CheckAppliance(
        EntityPrototype prototype,
        FoodRecipePrototype recipe,
        List<(EntityUid Uid, FixedPoint2 Volume)> carriers,
        SharedContainerSystem containers,
        SharedSolutionContainerSystem solutions)
    {
        var appliance = SEntity<CookingDeviceComponent>(SSpawnAtPosition(prototype.ID, _coordinates));
        var spawned = new List<EntityUid>();
        try
        {
            if (recipe.SecretRecipe)
            {
                var ev = new GetSecretRecipesEvent();
                SEntMan.EventBus.RaiseLocalEvent(appliance.Owner, ref ev);
                if (!ev.Recipes.Contains(recipe))
                    return "does not provide this secret recipe";
            }

            var solids = new Dictionary<string, int>();
            var stacks = SEntMan.System<SharedStackSystem>();
            var availableVolume = FixedPoint2.Zero;
            var containedReagents = new Dictionary<string, FixedPoint2>();
            foreach (var (ingredient, quantity) in recipe.IngredientsSolids)
            {
                if (quantity <= 0 || quantity != quantity.Int())
                    return $"{ingredient} has invalid solid quantity {quantity}";

                var remaining = quantity.Int();
                while (remaining > 0)
                {
                    var uid = SSpawnAtPosition(ingredient, _coordinates);
                    spawned.Add(uid);
                    var count = 1;
                    if (STryComp<StackComponent>(uid, out var stack))
                    {
                        var stackId = SProtoMan.Index(stack.StackTypeId).Spawn;
                        if (stackId.Id != ingredient.Id)
                            return $"{ingredient} is counted as {stackId} by cooking";

                        count = Math.Min(remaining, stacks.GetMaxCount(stack));
                        if (count <= 0)
                            return $"{ingredient} has no usable stack capacity";
                        stacks.SetCount((uid, stack), count);
                    }

                    if (!containers.Insert(uid, appliance.Comp.Storage))
                    {
                        var size = "no Item";
                        if (STryComp<ItemComponent>(uid, out var item))
                        {
                            var itemSize = item.Size;
                            size = itemSize.ToString();
                        }
                        return $"cannot insert {ingredient} ({size}); maximum size {appliance.Comp.MaxItemSize}, " +
                            $"capacity {appliance.Comp.Capacity}, already loaded {appliance.Comp.Storage.Count}";
                    }

                    if (solutions.TryGetDrainableSolution(uid, out _, out var drainable))
                    {
                        foreach (var (reagent, amount) in drainable.Contents)
                        {
                            containedReagents.TryGetValue(reagent.Prototype, out var existing);
                            containedReagents[reagent.Prototype] = existing + amount;
                        }

                        if (solutions.TryGetRefillableSolution(uid, out _, out var refillable) &&
                            ReferenceEquals(refillable, drainable))
                            availableVolume += drainable.AvailableVolume;
                    }

                    remaining -= count;
                }

                solids.Add(ingredient, quantity.Int());
            }

            var reagentVolume = FixedPoint2.Zero;
            foreach (var (reagent, quantity) in recipe.IngredientsReagents)
            {
                containedReagents.TryGetValue(reagent.Id, out var existing);
                if (quantity > existing)
                    reagentVolume += quantity - existing;
            }
            if (reagentVolume > availableVolume)
            {
                var (carrierUid, carrierVolume) = carriers.Where(c => containers.CanInsert(c.Uid, appliance.Comp.Storage))
                    .OrderByDescending(c => c.Volume).FirstOrDefault();
                if (carrierVolume <= 0)
                    return $"no room for a refillable, drainable reagent container ({reagentVolume - availableVolume}u needed)";

                var needed = (int)Math.Ceiling((double)(reagentVolume - availableVolume).Float() / carrierVolume.Float());
                if (needed > appliance.Comp.Capacity - appliance.Comp.Storage.Count)
                    return $"reagent containers require {needed} slots in addition to {appliance.Comp.Storage.Count} solid slots";

                var carrierId = SComp<MetaDataComponent>(carrierUid).EntityPrototype!.ID;
                for (var i = 0; i < needed; i++)
                {
                    var uid = SSpawnAtPosition(carrierId, _coordinates);
                    spawned.Add(uid);
                    if (!containers.Insert(uid, appliance.Comp.Storage))
                        return $"cannot insert reagent container {carrierId}";
                }
            }

            if (recipe.CookTime == 0 || recipe.IngredientsReagents.Any(r => r.Value.Int() <= 0))
                return "invalid cooking time or reagent quantity";

            var reagents = recipe.IngredientsReagents.ToDictionary(r => r.Key.Id, r => r.Value);
            for (uint time = 5; time <= appliance.Comp.MaxCookTime; time += 5)
            {
                appliance.Comp.CurrentCookTimerTime = time;
                if (CookingDeviceSystem.CanSatisfyRecipe(appliance.Comp, recipe, solids, reagents).Item2 > 0)
                    return null;
            }

            return $"no selectable cooking time matches recipe time {recipe.CookTime}s (maximum {appliance.Comp.MaxCookTime}s)";
        }
        finally
        {
            foreach (var uid in spawned)
                SDeleteNow(uid);
            SDeleteNow(appliance.Owner);
        }
    }
}
