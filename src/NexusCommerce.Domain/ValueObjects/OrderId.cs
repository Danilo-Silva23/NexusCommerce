using NexusCommerce.Domain.Common;

namespace NexusCommerce.Domain.ValueObjects;

public sealed record OrderId
{
    public Guid Value { get; }

    private OrderId(Guid value) => Value = value;

    public static Result<OrderId> Create(Guid value)
    {
        if (value == Guid.Empty)
            return Result.Failure<OrderId>("OrderId cannot be empty.");

        return Result.Success(new OrderId(value));
    }

    public static OrderId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
