using NexusCommerce.Domain.Common;

namespace NexusCommerce.Domain.ValueObjects;

public sealed record PaymentId
{
    public Guid Value { get; }

    private PaymentId(Guid value) => Value = value;

    public static Result<PaymentId> Create(Guid value)
    {
        if (value == Guid.Empty)
            return Result.Failure<PaymentId>("PaymentId cannot be empty.");

        return Result.Success(new PaymentId(value));
    }

    public static PaymentId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
