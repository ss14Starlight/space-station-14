using System;
using Content.Server._Starlight.Economy;
using Content.Shared._Starlight.CartridgeLoader.Cartridges;
using NUnit.Framework;

namespace Content.Tests.Server._Starlight.Economy;

[TestFixture]
public sealed class SpesoWalletLedgerTest
{
    [Test]
    public void ClearingRoundLedgerRemovesNanoChatBalances()
    {
        var ledger = new SpesoWalletLedger();
        ledger.SetBalance(1234, 500);
        ledger.AddTransaction(
            1234,
            new SpesoVaultLogEntry(
                SpesoVaultLogEntryType.Deposit,
                100,
                5,
                95,
                500,
                null,
                "Test character",
                "Test deposit",
                TimeSpan.Zero));

        ledger.Clear();

        Assert.That(ledger.GetBalance(1234), Is.Zero);
        Assert.That(ledger.GetTransactions(1234), Is.Empty);
    }
}
