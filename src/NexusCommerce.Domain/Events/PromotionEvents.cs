using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Events;

public sealed record PromotionCreatedEvent(PromotionId PromotionId, string Code) : DomainEvent;

public sealed record PromotionActivatedEvent(PromotionId PromotionId) : DomainEvent;

public sealed record PromotionDeactivatedEvent(PromotionId PromotionId) : DomainEvent;

public sealed record PromotionRedeemedEvent(PromotionId PromotionId, string Code) : DomainEvent;
