using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Shipping.Commands;

public sealed class MarkShipmentFailedCommandHandler(
    IShipmentRepository shipmentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<MarkShipmentFailedCommand, Result>
{
    public async Task<Result> Handle(MarkShipmentFailedCommand request, CancellationToken cancellationToken)
    {
        var idResult = ShipmentId.Create(request.ShipmentId);
        if (idResult.IsFailure)
            return Result.Failure(idResult.Error);

        var shipment = await shipmentRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (shipment is null)
            return Result.Failure("Shipment not found.", ErrorType.NotFound);

        var result = shipment.MarkAsFailed(request.Reason);
        if (result.IsFailure)
            return result;

        shipmentRepository.Update(shipment);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(shipment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(shipment.DomainEvents, cancellationToken);
        shipment.ClearDomainEvents();

        return Result.Success();
    }
}
