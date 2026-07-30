using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Sales.Commands;

public sealed class CancelOrderCommandHandler(
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<CancelOrderCommand, Result>
{
    public async Task<Result> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure(orderIdResult.Error);

        var order = await orderRepository.GetWithItemsAsync(orderIdResult.Value, cancellationToken);
        if (order is null)
            return Result.Failure("Order not found.", ErrorType.NotFound);

        var cancelResult = order.Cancel(request.Reason);
        if (cancelResult.IsFailure)
            return cancelResult;

        orderRepository.Update(order);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(order.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(order.DomainEvents, cancellationToken);
        order.ClearDomainEvents();

        return Result.Success();
    }
}
