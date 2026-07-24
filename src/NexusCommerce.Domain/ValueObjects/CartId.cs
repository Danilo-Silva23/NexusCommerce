using NexusCommerce.Domain.Common;

namespace NexusCommerce.Domain.ValueObjects;

public sealed record CartId
{
    public Guid Value { get; }

    private CartId(Guid value) => Value = value;

    public static Result<CartId> Create(Guid value)
    {
        if (value == Guid.Empty)
            return Result.Failure<CartId>("CartId cannot be empty.");

        return Result.Success(new CartId(value));
    }

    public static CartId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
