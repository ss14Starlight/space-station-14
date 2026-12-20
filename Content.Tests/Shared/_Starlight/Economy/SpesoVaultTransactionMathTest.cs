using Content.Shared._Starlight.Economy;
using NUnit.Framework;

namespace Content.Tests.Shared._Starlight.Economy;

[TestFixture]
public sealed class SpesoVaultTransactionMathTest
{
    [Test]
    public void TransfersChargeTheSenderAndRejectInsufficientFunds()
    {
        Assert.That(SpesoVaultTransactionMath.TryCalculateTransfer(105, 10, 100, out var transfer), Is.True);
        Assert.That(transfer.RecipientAmount, Is.EqualTo(100));
        Assert.That(transfer.Fee, Is.EqualTo(5));
        Assert.That(transfer.TotalDebit, Is.EqualTo(105));
        Assert.That(transfer.SenderBalanceAfter, Is.Zero);
        Assert.That(transfer.RecipientBalanceAfter, Is.EqualTo(110));
        Assert.That(SpesoVaultTransactionMath.TryCalculateTransfer(104, 0, 100, out _), Is.False);
    }

    [Test]
    public void WithdrawalsAndCreditConversionsRespectBalanceLimits()
    {
        Assert.That(SpesoVaultTransactionMath.TryCalculateWithdrawal(99, 100, out _), Is.False);

        Assert.That(SpesoVaultTransactionMath.TryCalculateCreditConversion(40, 100, out var balanceAfter), Is.True);
        Assert.That(balanceAfter, Is.EqualTo(140));
        Assert.That(SpesoVaultTransactionMath.TryCalculateCreditConversion(0, 0, out _), Is.False);
        Assert.That(SpesoVaultTransactionMath.TryCalculateCreditConversion(0, -1, out _), Is.False);
        Assert.That(SpesoVaultTransactionMath.TryCalculateCreditConversion(long.MaxValue, 1, out _), Is.False);
    }
}
