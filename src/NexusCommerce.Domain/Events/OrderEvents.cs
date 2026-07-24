using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Events;

/// <summary>
/// "Pedido foi criado". Fato consumado disparado por Order.Create.
///
/// Trade-off pedagógico: este evento NÃO carrega a lista de itens no payload.
/// Consumers (ex: OrderCreatedEventHandler reserva estoque) leem o Order
/// completo via IOrderRepository.GetWithItemsAsync após o commit.
/// </summary>
public sealed record OrderCreatedEvent(
    OrderId OrderId,
    CustomerId CustomerId,
    Money Total) : DomainEvent;

public sealed record OrderItemAddedEvent(
    OrderId OrderId,
    ProductId ProductId,
    Quantity Quantity,
    Money UnitPrice) : DomainEvent;

/// <summary>
/// Disparado quando a quantidade de um item JÁ EXISTENTE é incrementada
/// (Order.AddItem com productId que já está no pedido). Fato consumado.
/// </summary>
public sealed record OrderItemQuantityUpdatedEvent(
    OrderId OrderId,
    ProductId ProductId,
    Quantity NewQuantity) : DomainEvent;

/// <summary>
/// Disparado quando um desconto (cupom de Pricing) é aplicado ao Total do
/// pedido, sobrescrevendo o valor calculado a partir dos itens. Fecha o
/// Débito #4 (desconto era calculado no Application layer e descartado sem
/// nunca chegar a Order.Total).
/// </summary>
public sealed record OrderDiscountAppliedEvent(OrderId OrderId, Money NewTotal) : DomainEvent;

public sealed record OrderConfirmedEvent(OrderId OrderId, DateTime ConfirmedAt) : DomainEvent;

public sealed record OrderCancelledEvent(OrderId OrderId, string Reason, DateTime CancelledAt) : DomainEvent;
