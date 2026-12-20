using Content.IntegrationTests.Tests.Interaction;
using Content.Server._CD.NanoChat;
using Content.Server.CartridgeLoader;
using Content.Server._Starlight.CartridgeLoader.Cartridges;
using Content.Shared._CD.NanoChat;
using Content.Shared._Starlight.CartridgeLoader.Cartridges;
using Content.Shared.CartridgeLoader;
using Content.Shared.PDA;
using Content.Shared.Stacks;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Starlight.CartridgeLoader;

public sealed class SpesoVaultCartridgeTest : InteractionTest
{
    private const uint SenderNumber = 4_000_000_001;
    private const uint RecipientNumber = 4_000_000_002;
    private const uint MissingNumber = 4_000_000_003;

    [TestPrototypes] private const string TestPrototypes = @"
    -
        type: entity
        id: SpesoVaultTestPDAWithoutProgram
        parent: AssistantPDA
        components:
            -
                type: RemovePreinstalledPrograms
                programs:
                    -
                        SpesoVaultCartridge
";

    [Test]
    public async Task DepositAndTransferUseNanoChatIdsAndChargeTheSpecifiedFees()
    {
        var coordinates = SEntMan.GetCoordinates(PlayerCoords);
        var uninstalledPda = await SpawnEntity("SpesoVaultTestPDAWithoutProgram", coordinates);
        var senderPda = await SpawnEntity("AssistantPDA", coordinates);
        var recipientPda = await SpawnEntity("AssistantPDA", coordinates);
        var senderId = await SpawnEntity("AssistantIDCard", coordinates);
        var recipientId = await SpawnEntity("AssistantIDCard", coordinates);
        var duplicateRecipientId = await SpawnEntity("AssistantIDCard", coordinates);
        EntityUid installedSenderProgram = default;
        EntityUid installedRecipientProgram = default;

        await Server.WaitAssertion(() =>
        {
            SEntMan.GetComponent<PdaComponent>(senderPda).ContainedId = senderId;
            SEntMan.GetComponent<PdaComponent>(recipientPda).ContainedId = recipientId;

            var nanoChat = SEntMan.System<NanoChatSystem>();
            nanoChat.SetNumber((senderId, SEntMan.GetComponent<NanoChatCardComponent>(senderId)), SenderNumber);
            nanoChat.SetNumber((recipientId, SEntMan.GetComponent<NanoChatCardComponent>(recipientId)),
                RecipientNumber);
            nanoChat.SetNumber(
                (duplicateRecipientId, SEntMan.GetComponent<NanoChatCardComponent>(duplicateRecipientId)),
                RecipientNumber);
        });

        await RunTicks(5);
        await Server.WaitAssertion(() =>
        {
            var cartridgeLoader = SEntMan.System<CartridgeLoaderSystem>();
            Assert.That(
                cartridgeLoader.TryGetProgram<SpesoVaultCartridgeComponent>(
                    senderPda,
                    out var senderProgramUid,
                    installedOnly: true),
                Is.True);
            Assert.That(
                cartridgeLoader.TryGetProgram<SpesoVaultCartridgeComponent>(
                    recipientPda,
                    out var recipientProgramUid,
                    installedOnly: true),
                Is.True);
            installedSenderProgram = senderProgramUid!.Value;
            installedRecipientProgram = recipientProgramUid!.Value;
        });

        Target = SEntMan.GetNetEntity(uninstalledPda);
        await InteractUsing(("Credit", 10));
        await Server.WaitAssertion(() =>
        {
            var heldCash = HandSys.GetActiveItem((SPlayer, Hands));
            Assert.That(heldCash, Is.Not.Null);
            Assert.That(SEntMan.GetComponent<StackComponent>(heldCash!.Value).Count, Is.EqualTo(10));
        });

        Target = SEntMan.GetNetEntity(senderPda);
        await InteractUsing(("Credit", 100));
        await Server.WaitAssertion(() =>
        {
            Assert.That(HandSys.GetActiveItem((SPlayer, Hands)), Is.Null);
            SendWalletMessage(installedSenderProgram, senderPda, SpesoVaultUiAction.Transfer, 90, MissingNumber);
            SendWalletMessage(installedSenderProgram, senderPda, SpesoVaultUiAction.Transfer, 90, SenderNumber);
            SendWalletMessage(installedSenderProgram, senderPda, SpesoVaultUiAction.Transfer, 90, RecipientNumber);

            SEntMan.DeleteEntity(duplicateRecipientId);
            SendWalletMessage(installedSenderProgram, senderPda, SpesoVaultUiAction.Transfer, 90, RecipientNumber);
        });

        await Server.WaitAssertion(() =>
        {
            SendWalletMessage(installedSenderProgram, senderPda, SpesoVaultUiAction.Withdraw, 1);
            Assert.That(HandSys.GetActiveItem((SPlayer, Hands)), Is.Null);

            SendWalletMessage(installedRecipientProgram, recipientPda, SpesoVaultUiAction.Withdraw, 90);
            var withdrawnCash = HandSys.GetActiveItem((SPlayer, Hands));
            Assert.That(withdrawnCash, Is.Not.Null);
            Assert.That(SEntMan.GetComponent<StackComponent>(withdrawnCash!.Value).Count, Is.EqualTo(90));
        });

        await DeleteHeldEntity();
        await Server.WaitAssertion(() =>
            SEntMan.System<CartridgeLoaderSystem>().ActivateProgram(senderPda, installedSenderProgram));
        Target = SEntMan.GetNetEntity(senderPda);
        await Activate();
        await RunTicks(15);
        Assert.That(IsUiOpen(PdaUiKey.Key), Is.True);
    }

    private void SendWalletMessage(
        EntityUid program,
        EntityUid loader,
        SpesoVaultUiAction action,
        long amount,
        uint? recipient = null)
    {
        CartridgeMessageEvent message = new SpesoVaultUiMessageEvent(action, amount, recipient)
        {
            Actor = SPlayer, User = SPlayer, LoaderUid = SEntMan.GetNetEntity(loader),
        };
        SEntMan.EventBus.RaiseLocalEvent(program, message);
    }
}
