using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Payments.Commands;

public sealed class ConfirmPaymentCommandHandler(
    IPaymentRepository paymentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<ConfirmPaymentCommand, Result>
{
    public async Task<Result> Handle(ConfirmPaymentCommand request, CancellationToken cancellationToken)
    {
        // CORREÇÃO: antes ia direto pro repositório com o Guid cru, sem
        // validar — o único handler do projeto que pulava esse passo.
        var paymentIdResult = PaymentId.Create(request.PaymentId);
        if (paymentIdResult.IsFailure)
            return Result.Failure(paymentIdResult.Error);

        var payment = await paymentRepository.GetByIdAsync(paymentIdResult.Value, cancellationToken);
        if (payment is null)
            return Result.Failure("Payment not found.", ErrorType.NotFound);

        var confirmResult = payment.Confirm(request.TransactionId);
        if (confirmResult.IsFailure)
            return confirmResult;

        paymentRepository.Update(payment);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(payment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(payment.DomainEvents, cancellationToken);
        payment.ClearDomainEvents();

        return Result.Success();
    }
}
