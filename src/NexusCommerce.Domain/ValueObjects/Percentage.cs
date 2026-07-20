using NexusCommerce.Domain.Common;

namespace NexusCommerce.Domain.ValueObjects;

public sealed record Percentage
{
    public decimal Value { get; }

    private Percentage(decimal value) => Value = value;

    public static Result<Percentage> Create(decimal value)
    {
        if (value < 0 || value > 100)
            return Result.Failure<Percentage>("Percentage must be between 0 and 100.");

        var rounded = Math.Round(value, 4, MidpointRounding.AwayFromZero);
        return Result.Success(new Percentage(rounded));
    }

    public Money ApplyTo(Money money) => money * (Value / 100m);

    public override string ToString() => $"{Value}%";
}
