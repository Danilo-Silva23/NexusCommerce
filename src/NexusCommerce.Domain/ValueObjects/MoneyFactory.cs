using NexusCommerce.Domain.Common;

namespace NexusCommerce.Domain.ValueObjects;

public static class MoneyFactory
{
    public const string DefaultCurrency = "BRL";
    public const decimal MaxAmount = 1_000_000_000m;

    private static readonly HashSet<string> SupportedCurrencies = new(StringComparer.OrdinalIgnoreCase)
    {
        "BRL", "USD", "EUR"
    };

    public static Result<Money> Create(decimal amount, string currency = DefaultCurrency)
    {
        if (amount < 0)
            return Result.Failure<Money>("Money amount cannot be negative.");

        if (amount > MaxAmount)
            return Result.Failure<Money>($"Money amount cannot exceed {MaxAmount:N2}.");

        if (string.IsNullOrWhiteSpace(currency))
            return Result.Failure<Money>("Currency is required.");

        var normalizedCurrency = currency.Trim().ToUpperInvariant();

        if (normalizedCurrency.Length != 3)
            return Result.Failure<Money>("Currency must be a valid 3-letter ISO 4217 code.");

        if (!SupportedCurrencies.Contains(normalizedCurrency))
            return Result.Failure<Money>($"Currency '{normalizedCurrency}' is not supported.");

        var rounded = Math.Round(amount, 2, MidpointRounding.AwayFromZero);

        return Result.Success(new Money(rounded, normalizedCurrency));
    }

    public static Money Zero(string currency = DefaultCurrency) => new(0m, currency.Trim().ToUpperInvariant());
}
