using NexusCommerce.Domain.Common;

namespace NexusCommerce.Domain.ValueObjects;

public sealed record ShipmentId
{
    public Guid Value { get; }

    private ShipmentId(Guid value) => Value = value;

    public static Result<ShipmentId> Create(Guid value)
    {
        if (value == Guid.Empty)
            return Result.Failure<ShipmentId>("ShipmentId cannot be empty.");

        return Result.Success(new ShipmentId(value));
    }

    public static ShipmentId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
