using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Events;

public sealed record ShipmentCreatedEvent(ShipmentId ShipmentId, OrderId OrderId) : DomainEvent;

public sealed record ShipmentDispatchedEvent(ShipmentId ShipmentId, OrderId OrderId, string Carrier, string TrackingCode) : DomainEvent;

public sealed record ShipmentInTransitEvent(ShipmentId ShipmentId, OrderId OrderId) : DomainEvent;

public sealed record ShipmentDeliveredEvent(ShipmentId ShipmentId, OrderId OrderId, DateTime DeliveredAt) : DomainEvent;

public sealed record ShipmentFailedEvent(ShipmentId ShipmentId, OrderId OrderId, string Reason) : DomainEvent;
