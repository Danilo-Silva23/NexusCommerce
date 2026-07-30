using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Shipping.Commands;

public sealed class CreateShipmentCommandHandler(
    IShipmentRepository shipmentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<CreateShipmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateShipmentCommand request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure<Guid>(orderIdResult.Error);

        var existingShipment = await shipmentRepository.GetByOrderIdAsync(orderIdResult.Value, cancellationToken);
        if (existingShipment is not null)
            return Result.Failure<Guid>("A shipment already exists for this order.", ErrorType.Conflict);

        var shipmentResult = Shipment.Create(orderIdResult.Value, request.DeliveryAddress, request.WeightKg);
        if (shipmentResult.IsFailure)
            return Result.Failure<Guid>(shipmentResult.Error);

        var shipment = shipmentResult.Value;

        await shipmentRepository.AddAsync(shipment, cancellationToken);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return Result.Failure<Guid>(commitResult.Error, commitResult.ErrorType);

        await eventPublisher.PublishAsync(shipment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(shipment.DomainEvents, cancellationToken);
        shipment.ClearDomainEvents();

        return Result.Success(shipment.Id.Value);
    }
}
