using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Events;

public sealed record CartCreatedEvent(CartId CartId, CustomerId CustomerId, DateTime ExpiresAt) : DomainEvent;

public sealed record CartItemAddedEvent(CartId CartId, ProductId ProductId, Quantity Quantity) : DomainEvent;

/// <summary>
/// Disparado quando a quantidade de um item JÁ EXISTENTE no carrinho muda
/// (Cart.AddItem com productId já presente). Fato consumado.
/// </summary>
public sealed record CartItemQuantityUpdatedEvent(CartId CartId, ProductId ProductId, Quantity NewQuantity) : DomainEvent;

public sealed record CartItemRemovedEvent(CartId CartId, ProductId ProductId) : DomainEvent;

public sealed record CartConvertedToOrderEvent(CartId CartId, CustomerId CustomerId) : DomainEvent;

public sealed record CartExpiredEvent(CartId CartId) : DomainEvent;
