using NexusCommerce.Domain.Common;

namespace NexusCommerce.Domain.ValueObjects;

public sealed record ProductId
{
    public Guid Value { get; }

    private ProductId(Guid value) => Value = value;

    public static Result<ProductId> Create(Guid value)
    {
        if (value == Guid.Empty)
            return Result.Failure<ProductId>("ProductId cannot be empty.");

        return Result.Success(new ProductId(value));
    }

    public static ProductId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
