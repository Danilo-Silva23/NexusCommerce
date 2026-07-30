using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Shipping.Commands;

public sealed class DispatchShipmentCommandHandler(
    IShipmentRepository shipmentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<DispatchShipmentCommand, Result>
{
    public async Task<Result> Handle(DispatchShipmentCommand request, CancellationToken cancellationToken)
    {
        var idResult = ShipmentId.Create(request.ShipmentId);
        if (idResult.IsFailure)
            return Result.Failure(idResult.Error);

        var shipment = await shipmentRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (shipment is null)
            return Result.Failure("Shipment not found.", ErrorType.NotFound);

        var dispatchResult = shipment.Dispatch(request.Carrier, request.TrackingCode);
        if (dispatchResult.IsFailure)
            return dispatchResult;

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
