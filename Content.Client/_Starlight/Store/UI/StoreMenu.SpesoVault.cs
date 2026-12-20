using Content.Shared._Starlight.Store;
using Content.Shared.FixedPoint;

// ReSharper disable once CheckNamespace
namespace Content.Client.Store.Ui;

public sealed partial class StoreMenu
{
    /// <summary>
    /// Updates the displayed SpesoVault balance and recalculates listing affordability.
    /// </summary>
    public void UpdateSpesoWalletBalance(long balance)
    {
        var displayBalance = balance >= FixedPoint2.MaxValue.Int()
            ? FixedPoint2.MaxValue
            : FixedPoint2.New((int)balance);
        Balance[SpesoVaultStoreCurrency.Id] = displayBalance;

        var currency = _prototypeManager.Index(SpesoVaultStoreCurrency.Id);
        BalanceInfo.SetMessage(Loc.GetString(
            "store-ui-balance-display",
            ("amount", balance),
            ("currency", Loc.GetString(currency.DisplayName, ("amount", 1)))));

        UpdateListing();
    }
}
