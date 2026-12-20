using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Starlight.Economy.Atm;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ATMComponent : Component
{
    public const string DefaultWithdrawSoundPath = "/Audio/_Starlight/Misc/atm.ogg";
    public const string DefaultDepositSoundPath = "/Audio/_Starlight/Misc/atm_in.ogg";

    [DataField, AutoNetworkedField]
    public SoundSpecifier WithdrawSound = new SoundPathSpecifier(DefaultWithdrawSoundPath);

    [DataField, AutoNetworkedField]
    public SoundSpecifier DepositSound = new SoundPathSpecifier(DefaultDepositSoundPath);
}

[Serializable, NetSerializable]
public enum ATMUIKey
{
    Key
}
[Serializable, NetSerializable]
public sealed class ATMBuiState : BoundUserInterfaceState
{
    public int Balance { get; init; }
    public string? Message { get; init; }
    public bool IsError { get; init; }
    public string? WithdrawMessage { get; init; }
    public bool WithdrawMessageIsError { get; init; }
}
[RegisterComponent, NetworkedComponent]
public sealed partial class NTCashComponent : Component
{

}
[Serializable, NetSerializable]
public sealed class ATMWithdrawBuiMsg : BoundUserInterfaceMessage
{
    public int Amount { get; init; }
}

[Serializable, NetSerializable]
public sealed class ATMWithdrawToPdaBuiMsg : BoundUserInterfaceMessage
{
    public int Amount { get; init; }
}

[Serializable, NetSerializable]
public sealed class ATMTransferBuiMsg : BoundUserInterfaceMessage
{
    public string Recipient { get; init; } = string.Empty;

    public int Amount { get; init; }
}
