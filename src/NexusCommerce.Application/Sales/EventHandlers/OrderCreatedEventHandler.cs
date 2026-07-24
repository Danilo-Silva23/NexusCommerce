using Microsoft.Extensions.Logging;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Sales.EventHandlers;

/// <summary>
/// Reage a OrderCreatedEvent reservando estoque para cada item do pedido.
///
/// Regra de Ouro #2: cada reserva/liberação é sua própria transação atômica
/// via IUnitOfWork.CommitAsync — nunca compartilha commit com o Order.
///
/// CORREÇÃO (auditoria 2026-07-21): antes, uma falha de reserva em qualquer
/// item só era logada (LogWarning) e o loop continuava — o pedido ficava
/// com reserva PARCIAL, sem que ninguém compensasse isso. Agora: se qualquer
/// item falhar, o handler libera (ReleaseStock) tudo que já reservou nesta
/// execução e cancela o Order.
///
/// Isso NÃO fecha o Débito #3 (ainda existe uma janela de corrida entre a
/// checagem de disponibilidade em CreateOrderCommandHandler e a reserva
/// aqui) — apenas garante que uma falha detectada não seja silenciosamente
/// ignorada. A solução completa da corrida é o roadmap de Outbox Pattern.
/// </summary>
public sealed class OrderCreatedEventHandler(
    IOrderRepository orderRepository,
    IProductRepository productRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher,
    ILogger<OrderCreatedEventHandler> logger) : IDomainEventHandler<OrderCreatedEvent>
{
    public async Task HandleAsync(OrderCreatedEvent notification, CancellationToken cancellationToken)
    {
        var order = await orderRepository.GetWithItemsAsync(notification.OrderId, cancellationToken);
        if (order is null)
        {
            logger.LogError(
                "Order {OrderId} not found while processing OrderCreatedEvent.",
                notification.OrderId);
            throw new InvalidOperationException(
                $"Order {notification.OrderId} not found while processing OrderCreatedEvent.");
        }

        var reservedInThisRun = new List<(Product Product, Quantity Quantity)>();
        var failures = new List<string>();

        foreach (var item in order.Items)
        {
            var product = await productRepository.GetByIdAsync(item.ProductId, cancellationToken);
            if (product is null)
            {
                failures.Add($"Product {item.ProductId} not found.");
                logger.LogWarning(
                    "Product {ProductId} not found while reserving stock for order {OrderId}.",
                    item.ProductId,
                    order.Id);
                continue;
            }

            var reserveResult = product.ReserveStock(order.Id, item.Quantity);
            if (reserveResult.IsFailure)
            {
                failures.Add($"Product {item.ProductId}: {reserveResult.Error}");
                logger.LogWarning(
                    "Failed to reserve stock for product {ProductId} in order {OrderId}: {Error}",
                    item.ProductId,
                    order.Id,
                    reserveResult.Error);
                continue;
            }

            productRepository.Update(product);
            await unitOfWork.CommitAsync(cancellationToken);
            await eventPublisher.PublishAsync(product.DomainEvents, cancellationToken);
            await domainEventDispatcher.DispatchAsync(product.DomainEvents, cancellationToken);
            product.ClearDomainEvents();

            reservedInThisRun.Add((product, item.Quantity));
        }

        if (failures.Count == 0)
            return;

        logger.LogError(
            "Order {OrderId} failed to reserve stock for {FailureCount} item(s); compensating (releasing reservations and cancelling order).",
            order.Id,
            failures.Count);

        foreach (var (product, quantity) in reservedInThisRun)
        {
            var releaseResult = product.ReleaseStock(order.Id, quantity);
            if (releaseResult.IsFailure)
            {
                // Não deveria acontecer (acabamos de reservar essa quantidade), mas
                // se acontecer, registramos como erro crítico — estoque pode ficar
                // reservado indefinidamente para um pedido cancelado.
                logger.LogError(
                    "Compensation failed: could not release stock for product {ProductId} on order {OrderId}: {Error}",
                    product.Id,
                    order.Id,
                    releaseResult.Error);
                continue;
            }

            productRepository.Update(product);
            await unitOfWork.CommitAsync(cancellationToken);
            await eventPublisher.PublishAsync(product.DomainEvents, cancellationToken);
            await domainEventDispatcher.DispatchAsync(product.DomainEvents, cancellationToken);
            product.ClearDomainEvents();
        }

        var cancelResult = order.Cancel($"Insufficient stock: {string.Join("; ", failures)}");
        if (cancelResult.IsFailure)
        {
            logger.LogError(
                "Could not cancel order {OrderId} after stock reservation failure: {Error}",
                order.Id,
                cancelResult.Error);
            return;
        }

        orderRepository.Update(order);
        await unitOfWork.CommitAsync(cancellationToken);
        await eventPublisher.PublishAsync(order.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(order.DomainEvents, cancellationToken);
        order.ClearDomainEvents();
    }
}
