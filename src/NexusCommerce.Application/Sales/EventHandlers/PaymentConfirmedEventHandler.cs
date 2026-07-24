using Microsoft.Extensions.Logging;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Sales;

namespace NexusCommerce.Application.Sales.EventHandlers;

/// <summary>
/// Reage a PaymentConfirmedEvent confirmando o Order correspondente.
///
/// Regra de Ouro #2: este handler toca APENAS o agregado Order.
///
/// CORREÇÃO (auditoria 2026-07-21): quando order.Confirm() falha, o pagamento
/// já foi confirmado (dinheiro capturado) mas o pedido não pôde acompanhar —
/// isso é uma inconsistência financeira real, não um aviso operacional
/// comum. Elevado de LogWarning para LogError.
///
/// TODO (roadmap Débito #3): hoje isso só fica registrado em log. Falta uma
/// fila de reconciliação/dead-letter para intervenção manual — Payment não
/// expõe uma operação de estorno automático nesta fase do projeto.
/// </summary>
public sealed class PaymentConfirmedEventHandler(
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher,
    ILogger<PaymentConfirmedEventHandler> logger) : IDomainEventHandler<PaymentConfirmedEvent>
{
    public async Task HandleAsync(PaymentConfirmedEvent notification, CancellationToken cancellationToken)
    {
        var order = await orderRepository.GetWithItemsAsync(notification.OrderId, cancellationToken);
        if (order is null)
        {
            logger.LogError(
                "Order {OrderId} not found while processing PaymentConfirmedEvent for payment {PaymentId}.",
                notification.OrderId,
                notification.PaymentId);
            throw new InvalidOperationException(
                $"Order {notification.OrderId} not found while processing PaymentConfirmedEvent.");
        }

        var confirmResult = order.Confirm();
        if (confirmResult.IsFailure)
        {
            logger.LogError(
                "Payment {PaymentId} was confirmed but order {OrderId} could not be auto-confirmed: {Error}. Manual reconciliation required.",
                notification.PaymentId,
                order.Id,
                confirmResult.Error);
            return;
        }

        orderRepository.Update(order);
        await unitOfWork.CommitAsync(cancellationToken);
        await eventPublisher.PublishAsync(order.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(order.DomainEvents, cancellationToken);
        order.ClearDomainEvents();

        logger.LogInformation(
            "Order {OrderId} auto-confirmed after payment {PaymentId}.",
            order.Id,
            notification.PaymentId);
    }
}
