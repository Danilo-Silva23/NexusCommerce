using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Events;

public sealed record CustomerRegisteredEvent(CustomerId CustomerId, Email Email, DateTime RegisteredAt) : DomainEvent;

public sealed record CustomerEmailChangedEvent(CustomerId CustomerId, Email OldEmail, Email NewEmail) : DomainEvent;
