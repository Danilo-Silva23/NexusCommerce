using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Payments;

namespace NexusCommerce.Application.Payments.Commands;

public sealed class FailPaymentCommandHandler(
    IPaymentRepository paymentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<FailPaymentCommand, Result>
{
    public async Task<Result> Handle(FailPaymentCommand request, CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetByIdAsync(request.PaymentId, cancellationToken);
        if (payment is null)
            return Result.Failure("Payment not found.");

        var failResult = payment.Fail(request.FailureReason);
        if (failResult.IsFailure)
            return failResult;

        paymentRepository.Update(payment);
        await unitOfWork.CommitAsync(cancellationToken);
        await eventPublisher.PublishAsync(payment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(payment.DomainEvents, cancellationToken);
        payment.ClearDomainEvents();

        return Result.Success();
    }
}
