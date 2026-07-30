using Microsoft.Extensions.Logging;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Sales;

namespace NexusCommerce.Application.Sales.EventHandlers;

/// <summary>
/// Reage a PaymentConfirmedEvent confirmando o Order correspondente.
///
/// CORREÇÃO (fechando Débito #3 aqui também): commit agora usa
/// CommitOrConflictAsync. Um conflito de concorrência neste ponto (Order
/// alterado por outra operação entre o GetWithItemsAsync e este commit)
/// entra na MESMA categoria de "não pôde confirmar" que já existia pra
/// order.Confirm() falhar — LogError + necessidade de reconciliação manual,
/// sem retry automático.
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

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
        {
            logger.LogError(
                "Payment {PaymentId} was confirmed but order {OrderId} could not be committed due to a concurrency conflict: {Error}. Manual reconciliation required.",
                notification.PaymentId,
                order.Id,
                commitResult.Error);
            return;
        }

        await eventPublisher.PublishAsync(order.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(order.DomainEvents, cancellationToken);
        order.ClearDomainEvents();

        logger.LogInformation(
            "Order {OrderId} auto-confirmed after payment {PaymentId}.",
            order.Id,
            notification.PaymentId);
    }
}
