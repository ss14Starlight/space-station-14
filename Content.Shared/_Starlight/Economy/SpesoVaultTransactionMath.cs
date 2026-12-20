using Content.Shared.FixedPoint;

namespace Content.Shared._Starlight.Economy;

public readonly record struct SpesoDepositBreakdown(
    long GrossAmount,
    long Fee,
    long CreditedAmount,
    long BalanceAfter);

public readonly record struct SpesoTransferBreakdown(
    long RecipientAmount,
    long Fee,
    long TotalDebit,
    long SenderBalanceAfter,
    long RecipientBalanceAfter);

public static partial class SpesoVaultTransactionMath
{
    public const int FeePercent = 5;
    private const long FeeDivisor = 100 / FeePercent;

    public static long CalculateFee(long amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount));

        return amount / FeeDivisor + (amount % FeeDivisor == 0 ? 0 : 1);
    }

    public static long CeilingToWholeSpesos(FixedPoint2 amount)
    {
        if (amount < FixedPoint2.Zero)
            throw new ArgumentOutOfRangeException(nameof(amount));

        var hundredths = (long)amount.Value;
        return hundredths / 100 + (hundredths % 100 == 0 ? 0 : 1);
    }

    public static bool TryCalculateDeposit(long balance, long grossAmount, out SpesoDepositBreakdown breakdown)
    {
        breakdown = default;

        if (balance < 0 || grossAmount <= 0)
            return false;

        var fee = CalculateFee(grossAmount);
        var credited = grossAmount - fee;

        if (balance > long.MaxValue - credited)
            return false;

        breakdown = new SpesoDepositBreakdown(grossAmount, fee, credited, balance + credited);
        return true;
    }

    public static bool TryCalculateCreditConversion(long balance, long creditAmount, out long balanceAfter)
    {
        balanceAfter = 0;

        if (balance < 0 || creditAmount <= 0 || balance > long.MaxValue - creditAmount)
            return false;

        balanceAfter = balance + creditAmount;
        return true;
    }

    public static bool TryCalculateWithdrawal(long balance, long amount, out long balanceAfter)
    {
        balanceAfter = 0;

        if (balance < 0 || amount <= 0 || amount > balance)
            return false;

        balanceAfter = balance - amount;
        return true;
    }

    public static bool TryCalculateTransfer(
        long senderBalance,
        long recipientBalance,
        long recipientAmount,
        out SpesoTransferBreakdown breakdown)
    {
        breakdown = default;

        if (senderBalance < 0 || recipientBalance < 0 || recipientAmount <= 0)
            return false;

        var fee = CalculateFee(recipientAmount);
        if (recipientAmount > long.MaxValue - fee)
            return false;

        var totalDebit = recipientAmount + fee;
        if (senderBalance < totalDebit || recipientBalance > long.MaxValue - recipientAmount)
            return false;

        breakdown = new SpesoTransferBreakdown(
            recipientAmount,
            fee,
            totalDebit,
            senderBalance - totalDebit,
            recipientBalance + recipientAmount);
        return true;
    }
}
