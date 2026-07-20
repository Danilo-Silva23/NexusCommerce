using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Events;

public sealed record PaymentInitiatedEvent(Guid PaymentId, OrderId OrderId, Money Amount) : DomainEvent;

public sealed record PaymentConfirmedEvent(Guid PaymentId, OrderId OrderId, string TransactionId) : DomainEvent;

public sealed record PaymentFailedEvent(Guid PaymentId, OrderId OrderId, string FailureReason) : DomainEvent;
