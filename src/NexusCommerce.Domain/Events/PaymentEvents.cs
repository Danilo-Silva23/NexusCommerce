using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Events;

public sealed record PaymentInitiatedEvent(PaymentId PaymentId, OrderId OrderId, Money Amount) : DomainEvent;

public sealed record PaymentConfirmedEvent(PaymentId PaymentId, OrderId OrderId, string TransactionId) : DomainEvent;

public sealed record PaymentFailedEvent(PaymentId PaymentId, OrderId OrderId, string FailureReason) : DomainEvent;
