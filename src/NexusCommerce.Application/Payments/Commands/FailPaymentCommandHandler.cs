using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Payments.Commands;

public sealed class FailPaymentCommandHandler(
    IPaymentRepository paymentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<FailPaymentCommand, Result>
{
    public async Task<Result> Handle(FailPaymentCommand request, CancellationToken cancellationToken)
    {
        var paymentIdResult = PaymentId.Create(request.PaymentId);
        if (paymentIdResult.IsFailure)
            return Result.Failure(paymentIdResult.Error);

        var payment = await paymentRepository.GetByIdAsync(paymentIdResult.Value, cancellationToken);
        if (payment is null)
            return Result.Failure("Payment not found.", ErrorType.NotFound);

        var failResult = payment.Fail(request.FailureReason);
        if (failResult.IsFailure)
            return failResult;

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
