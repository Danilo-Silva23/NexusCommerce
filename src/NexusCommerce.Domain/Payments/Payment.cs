using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Payments;

public sealed class Payment : AggregateRoot<PaymentId>
{
    public OrderId OrderId { get; private set; } = null!;
    public Money Amount { get; private set; } = null!;
    public PaymentStatus Status { get; private set; }
    public string? TransactionId { get; private set; }
    public string? FailureReason { get; private set; }
    public DateTime InitiatedAt { get; private set; }
    public DateTime? ResolvedAt { get; private set; }

    private Payment() { }

    private Payment(PaymentId id, OrderId orderId, Money amount) : base(id)
    {
        OrderId = orderId;
        Amount = amount;
        Status = PaymentStatus.Initiated;
        InitiatedAt = DateTime.UtcNow;
    }

    public static Payment Initiate(OrderId orderId, Money amount)
    {
        var payment = new Payment(PaymentId.New(), orderId, amount);
        payment.AddDomainEvent(new PaymentInitiatedEvent(payment.Id, orderId, amount));
        return payment;
    }

    public Result Confirm(string transactionId)
    {
        if (Status != PaymentStatus.Initiated)
            return Result.Failure("Only initiated payments can be confirmed.");

        if (string.IsNullOrWhiteSpace(transactionId))
            return Result.Failure("Transaction id is required to confirm a payment.");

        Status = PaymentStatus.Confirmed;
        TransactionId = transactionId;
        ResolvedAt = DateTime.UtcNow;

        AddDomainEvent(new PaymentConfirmedEvent(Id, OrderId, transactionId));

        return Result.Success();
    }

    public Result Fail(string failureReason)
    {
        if (Status != PaymentStatus.Initiated)
            return Result.Failure("Only initiated payments can fail.");

        if (string.IsNullOrWhiteSpace(failureReason))
            return Result.Failure("Failure reason is required.");

        Status = PaymentStatus.Failed;
        FailureReason = failureReason;
        ResolvedAt = DateTime.UtcNow;

        AddDomainEvent(new PaymentFailedEvent(Id, OrderId, failureReason));

        return Result.Success();
    }
}
