using NexusCommerce.Domain.Common;

namespace NexusCommerce.Domain.ValueObjects;

public sealed record Money
{
    public decimal Amount { get; }
    public string Currency { get; }

    internal Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public bool IsZero() => Amount == 0m;
    public bool IsPositive() => Amount > 0m;

    public static Money operator +(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return new Money(left.Amount + right.Amount, left.Currency);
    }

    /// <summary>
    /// Subtraction is exposed as a method (not an operator) because the result can violate
    /// the "Amount never negative" invariant — an expected business outcome (e.g. refund
    /// exceeding balance), not a technical error, so it goes through Result instead of throwing.
    /// </summary>
    public static Result<Money> Subtract(Money left, Money right)
    {
        EnsureSameCurrency(left, right);

        var difference = left.Amount - right.Amount;
        if (difference < 0)
            return Result.Failure<Money>("Resulting amount cannot be negative.");

        return Result.Success(new Money(difference, left.Currency));
    }

    public static Money operator *(Money money, decimal factor)
    {
        if (factor < 0)
            throw new ArgumentOutOfRangeException(nameof(factor), "Factor cannot be negative.");

        var result = Math.Round(money.Amount * factor, 2, MidpointRounding.AwayFromZero);
        return new Money(result, money.Currency);
    }

    public static bool operator >(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return left.Amount > right.Amount;
    }

    public static bool operator <(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return left.Amount < right.Amount;
    }

    public static bool operator >=(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return left.Amount >= right.Amount;
    }

    public static bool operator <=(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return left.Amount <= right.Amount;
    }

    private static void EnsureSameCurrency(Money left, Money right)
    {
        if (left.Currency != right.Currency)
            throw new InvalidOperationException(
                $"Cannot operate on Money with different currencies: {left.Currency} and {right.Currency}.");
    }

    public override string ToString() => $"{Amount:N2} {Currency}";
}
