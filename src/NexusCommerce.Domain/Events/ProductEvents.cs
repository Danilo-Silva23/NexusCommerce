using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Events;

public sealed record ProductRegisteredEvent(ProductId ProductId, string Name, Money Price) : DomainEvent;

public sealed record ProductStockReservedEvent(ProductId ProductId, OrderId OrderId, Quantity Quantity) : DomainEvent;

public sealed record ProductStockReleasedEvent(ProductId ProductId, OrderId OrderId, Quantity Quantity) : DomainEvent;

public sealed record ProductStockDepletedEvent(ProductId ProductId, DateTime DepletedAt) : DomainEvent;

public sealed record ProductStockReplenishedEvent(ProductId ProductId, int Amount) : DomainEvent;
