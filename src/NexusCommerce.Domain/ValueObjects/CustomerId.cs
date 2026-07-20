using NexusCommerce.Domain.Common;

namespace NexusCommerce.Domain.ValueObjects;

public sealed record CustomerId
{
    public Guid Value { get; }

    private CustomerId(Guid value) => Value = value;

    public static Result<CustomerId> Create(Guid value)
    {
        if (value == Guid.Empty)
            return Result.Failure<CustomerId>("CustomerId cannot be empty.");

        return Result.Success(new CustomerId(value));
    }

    public static CustomerId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
