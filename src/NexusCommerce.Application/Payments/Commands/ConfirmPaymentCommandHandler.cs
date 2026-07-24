using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Payments;

namespace NexusCommerce.Application.Payments.Commands;

public sealed class ConfirmPaymentCommandHandler(
    IPaymentRepository paymentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<ConfirmPaymentCommand, Result>
{
    public async Task<Result> Handle(ConfirmPaymentCommand request, CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetByIdAsync(request.PaymentId, cancellationToken);
        if (payment is null)
            return Result.Failure("Payment not found.");

        var confirmResult = payment.Confirm(request.TransactionId);
        if (confirmResult.IsFailure)
            return confirmResult;

        paymentRepository.Update(payment);
        await unitOfWork.CommitAsync(cancellationToken);
        await eventPublisher.PublishAsync(payment.DomainEvents, cancellationToken);

        // Dispara in-process: PaymentConfirmedEventHandler chama order.Confirm().
        await domainEventDispatcher.DispatchAsync(payment.DomainEvents, cancellationToken);
        payment.ClearDomainEvents();

        return Result.Success();
    }
}
