using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Payments.Commands;

/// <summary>
/// Sales é o "Customer" nesta relação Customer/Supplier: este handler
/// modela o pedido de cobrança que Sales dispara sobre Payment. Toca apenas
/// o aggregate Payment (Regra de Ouro #2) — o Order permanece Pending até
/// que PaymentConfirmedEvent seja consumido por PaymentConfirmedEventHandler.
/// </summary>
public sealed class InitiatePaymentCommandHandler(
    IOrderRepository orderRepository,
    IPaymentRepository paymentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<InitiatePaymentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(InitiatePaymentCommand request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure<Guid>(orderIdResult.Error);

        var order = await orderRepository.GetByIdAsync(orderIdResult.Value, cancellationToken);
        if (order is null)
            return Result.Failure<Guid>("Order not found.");

        if (order.Status != OrderStatus.Pending)
            return Result.Failure<Guid>($"Payment can only be initiated for pending orders. Current status: {order.Status}.");

        var existingPayment = await paymentRepository.GetByOrderIdAsync(orderIdResult.Value, cancellationToken);
        if (existingPayment is not null && existingPayment.Status == PaymentStatus.Initiated)
            return Result.Failure<Guid>("A payment is already in progress for this order.");

        var payment = Payment.Initiate(orderIdResult.Value, order.Total);

        await paymentRepository.AddAsync(payment, cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);
        await eventPublisher.PublishAsync(payment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(payment.DomainEvents, cancellationToken);
        payment.ClearDomainEvents();

        return Result.Success(payment.Id);
    }
}
