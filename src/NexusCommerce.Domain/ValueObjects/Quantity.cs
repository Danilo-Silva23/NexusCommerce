using NexusCommerce.Domain.Common;

namespace NexusCommerce.Domain.ValueObjects;

public sealed record Quantity
{
    private const int MaxValue = 10_000;

    public int Value { get; }

    private Quantity(int value) => Value = value;

    public static Result<Quantity> Create(int value)
    {
        if (value <= 0)
            return Result.Failure<Quantity>("Quantity must be greater than zero.");

        if (value > MaxValue)
            return Result.Failure<Quantity>($"Quantity cannot exceed {MaxValue} units.");

        return Result.Success(new Quantity(value));
    }

    public Result<Quantity> Add(Quantity other) => Create(Value + other.Value);

    public override string ToString() => Value.ToString();
}
