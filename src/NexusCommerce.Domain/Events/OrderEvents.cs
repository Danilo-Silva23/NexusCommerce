using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Events;

public sealed record OrderCreatedEvent(OrderId OrderId, CustomerId CustomerId, Money Total) : DomainEvent;

public sealed record OrderItemAddedEvent(OrderId OrderId, ProductId ProductId, Quantity Quantity, Money UnitPrice) : DomainEvent;

public sealed record OrderConfirmedEvent(OrderId OrderId, DateTime ConfirmedAt) : DomainEvent;

public sealed record OrderCancelledEvent(OrderId OrderId, string Reason, DateTime CancelledAt) : DomainEvent;
