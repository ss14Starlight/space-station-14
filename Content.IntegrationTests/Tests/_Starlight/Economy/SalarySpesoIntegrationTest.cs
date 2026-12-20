using System.Collections.Generic;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server._CD.NanoChat;
using Content.Server.CartridgeLoader;
using Content.Server.Mind;
using Content.Server.Roles;
using Content.Server._NullLink.PlayerData;
using Content.Server._Starlight.CartridgeLoader.Cartridges;
using Content.Server._Starlight.Economy;
using Content.Shared._CD.NanoChat;
using Content.Shared._NullLink;
using Content.Shared._Starlight.CCVar;
using Content.Shared._Starlight.CartridgeLoader.Cartridges;
using Content.Shared._Starlight.Economy;
using Content.Shared.GameTicking;
using Content.Shared.Inventory;
using Content.Shared.PDA;
using Content.Shared.Preferences;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Starlight.Economy;

public sealed class SalarySpesoIntegrationTest : InteractionTest
{
    private const uint NanoChatNumber = 4_000_000_777;
    private static readonly ProtoId<SalariesPrototype> _salariesPrototypeId = "standart";

    protected override string PlayerPrototype => "MobHuman";

    [TestPrototypes] private const string TestPrototypes = @"
    -
        type: entity
        id: SalarySpesoIntegrationUniform
        components:
            -
                type: Clothing
                slots:
                    -
                        innerclothing
";

    [Test]
    public async Task CreditSalaryIsFlatAndRoundStartSpesoUsesJobSalary()
    {
        var coordinates = SEntMan.GetCoordinates(PlayerCoords);
        var uniform = await SpawnEntity("SalarySpesoIntegrationUniform", coordinates);
        var pda = await SpawnEntity("AssistantPDA", coordinates);
        await RunTicks(2);

        var originalCreditAmount = Server.CfgMan.GetCVar(StarlightCCVars.SalaryCreditAmount);
        var originalSalaryMultiplier = Server.CfgMan.GetCVar(StarlightCCVars.SalaryMultiplier);
        var nullLinkPlayerManager = Server.ResolveDependency<INullLinkPlayerManager>();
        PlayerData salaryPlayerData = default!;
        System.Collections.Immutable.ImmutableHashSet<ulong> originalRoles = [];
        var hasSalaryPlayerData = false;
        try
        {
            await Server.WaitAssertion(() =>
            {
                Server.CfgMan.SetCVar(StarlightCCVars.SalaryCreditAmount, 50);
                Server.CfgMan.SetCVar(StarlightCCVars.SalaryMultiplier, 2f);
                if (nullLinkPlayerManager.TryGetPlayerData(ServerSession.UserId, out var playerData))
                {
                    salaryPlayerData = playerData;
                    originalRoles = salaryPlayerData.Roles;
                    salaryPlayerData.Roles = [];
                    hasSalaryPlayerData = true;
                }

                var pdaComponent = SEntMan.GetComponent<PdaComponent>(pda);
                Assert.That(pdaComponent.ContainedId, Is.Not.Null);
                var idCard = pdaComponent.ContainedId!.Value;
                SEntMan.System<NanoChatSystem>().SetNumber(
                    (idCard, SEntMan.GetComponent<NanoChatCardComponent>(idCard)),
                    NanoChatNumber);

                var inventory = SEntMan.System<InventorySystem>();
                Assert.That(inventory.TryEquip(SPlayer, uniform, "jumpsuit"), Is.True);

                var mindSystem = SEntMan.System<MindSystem>();
                var mind = mindSystem.CreateMind(ServerSession.UserId, "Payroll Subject");
                mindSystem.TransferTo(mind, SPlayer, mind: mind);
                SEntMan.System<RoleSystem>().MindAddJobRole(
                    mind.Owner,
                    jobPrototype: "Assistant",
                    silent: true);

                var resources = Server.ResolveDependency<ISharedNullLinkPlayerResourcesManager>();
                Assert.That(resources.TrySetResource(SPlayer, "credits", 100), Is.True);

                var wallet = SEntMan.System<SpesoWalletSystem>();
                wallet.SetBalance(NanoChatNumber, 0);
                var salary = SEntMan.System<SalarySystem>();

                Assert.That(HandSys.TryPickup(SPlayer, pda, checkActionBlocker: false), Is.True);
                Assert.That(wallet.TryGetWalletForHolder(SPlayer, out _, out _), Is.True);
                var firstCreditPayout = salary.PaySalary(ServerSession);
                Assert.That(firstCreditPayout, Is.EqualTo(100));
                Assert.That(resources.TryGetResource(SPlayer, "credits", out var credits), Is.True);
                Assert.That(credits, Is.EqualTo(100 + firstCreditPayout));
                Assert.That(wallet.GetBalance(NanoChatNumber), Is.Zero);

                var aiSpesoSalary = ProtoMan.Index(_salariesPrototypeId).Jobs["StationAi"];
                SEntMan.EnsureComponent<StationAiHeldComponent>(SPlayer);
                salary.OnPlayerSpawnComplete(
                    new PlayerSpawnCompleteEvent(
                        SPlayer,
                        ServerSession,
                        "StationAi",
                        lateJoin: false,
                        silent: true,
                        joinOrder: 1,
                        station: SPlayer,
                        profile: new HumanoidCharacterProfile()));
                Assert.That(wallet.GetBalance(NanoChatNumber), Is.EqualTo(aiSpesoSalary * 2));
                Assert.That(resources.TryGetResource(SPlayer, "credits", out credits), Is.True);
                Assert.That(credits, Is.EqualTo(100 + firstCreditPayout));
                SEntMan.RemoveComponent<StationAiHeldComponent>(SPlayer);
                wallet.SetBalance(NanoChatNumber, 0);

                Server.CfgMan.SetCVar(StarlightCCVars.SalaryCreditAmount, 25);
                Assert.That(inventory.TryEquip(SPlayer, pda, "id"), Is.True);
                Assert.That(
                    SEntMan.System<CartridgeLoaderSystem>().TryGetProgram<SpesoVaultCartridgeComponent>(
                        pda,
                        out _,
                        installedOnly: true),
                    Is.True);
                Assert.That(wallet.TryGetWalletForHolder(SPlayer, out var walletNumber, out _), Is.True);
                Assert.That(walletNumber, Is.EqualTo(NanoChatNumber));

                var secondCreditPayout = salary.PaySalary(ServerSession);
                Assert.That(secondCreditPayout, Is.EqualTo(50));
                Assert.That(resources.TryGetResource(SPlayer, "credits", out credits), Is.True);
                var creditsBeforeStartBonus = credits;
                Assert.That(credits, Is.EqualTo(100 + firstCreditPayout + secondCreditPayout));

                var regularSpesoSalary = wallet.GetBalance(NanoChatNumber);
                Assert.That(
                    regularSpesoSalary,
                    Is.EqualTo(ProtoMan.Index(_salariesPrototypeId).Jobs["Assistant"]));
                var regularTransaction = wallet.GetTransactions(NanoChatNumber)[0];
                Assert.That(regularTransaction.Type, Is.EqualTo(SpesoVaultLogEntryType.Salary));
                Assert.That(regularTransaction.Amount, Is.EqualTo(regularSpesoSalary));

                var salarySystem = SEntMan.System<SalarySystem>();
                salarySystem.OnPlayerSpawnComplete(
                    new PlayerSpawnCompleteEvent(
                        SPlayer,
                        ServerSession,
                        "Assistant",
                        lateJoin: true,
                        silent: true,
                        joinOrder: 1,
                        station: SPlayer,
                        profile: new HumanoidCharacterProfile()));
                Assert.That(wallet.GetBalance(NanoChatNumber), Is.EqualTo(regularSpesoSalary));

                salarySystem.OnPlayerSpawnComplete(
                    new PlayerSpawnCompleteEvent(
                        SPlayer,
                        ServerSession,
                        "Assistant",
                        lateJoin: false,
                        silent: true,
                        joinOrder: 1,
                        station: SPlayer,
                        profile: new HumanoidCharacterProfile()));
                Assert.That(resources.TryGetResource(SPlayer, "credits", out credits), Is.True);
                Assert.That(credits, Is.EqualTo(creditsBeforeStartBonus));
                Assert.That(wallet.GetBalance(NanoChatNumber), Is.EqualTo(regularSpesoSalary * 3));

                var roundStartTransaction = wallet.GetTransactions(NanoChatNumber)[0];
                Assert.That(roundStartTransaction.Type, Is.EqualTo(SpesoVaultLogEntryType.Salary));
                Assert.That(roundStartTransaction.Amount, Is.EqualTo(regularSpesoSalary * 2));

                Assert.That(resources.TryGetResources(ServerSession, out var currentResources), Is.True);
                var savedResources = new Dictionary<string, double>(currentResources!);
                var walletBeforeMissingCredits = wallet.GetBalance(NanoChatNumber);
                Assert.That(resources.TrySetResources(ServerSession, new Dictionary<string, double>()), Is.True);
                Assert.That(salary.PaySalary(ServerSession), Is.Zero);
                Assert.That(wallet.GetBalance(NanoChatNumber), Is.EqualTo(walletBeforeMissingCredits + regularSpesoSalary));
                Assert.That(resources.TryGetResource(ServerSession, "credits", out _), Is.False);
                Assert.That(resources.TrySetResources(ServerSession, savedResources), Is.True);
            });
        }
        finally
        {
            await Server.WaitAssertion(() =>
            {
                Server.CfgMan.SetCVar(StarlightCCVars.SalaryCreditAmount, originalCreditAmount);
                Server.CfgMan.SetCVar(StarlightCCVars.SalaryMultiplier, originalSalaryMultiplier);
                if (hasSalaryPlayerData)
                    salaryPlayerData.Roles = originalRoles;
            });
        }
    }
}
