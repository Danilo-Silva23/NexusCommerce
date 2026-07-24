using NexusCommerce.Domain.Common;

namespace NexusCommerce.Domain.ValueObjects;

public sealed record PromotionId
{
    public Guid Value { get; }

    private PromotionId(Guid value) => Value = value;

    public static Result<PromotionId> Create(Guid value)
    {
        if (value == Guid.Empty)
            return Result.Failure<PromotionId>("PromotionId cannot be empty.");

        return Result.Success(new PromotionId(value));
    }

    public static PromotionId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
