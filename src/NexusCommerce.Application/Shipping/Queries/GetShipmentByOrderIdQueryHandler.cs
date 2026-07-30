using MediatR;
using NexusCommerce.Application.Shipping.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Shipping.Queries;

public sealed class GetShipmentByOrderIdQueryHandler(IShipmentRepository shipmentRepository)
    : IRequestHandler<GetShipmentByOrderIdQuery, Result<ShipmentDto>>
{
    public async Task<Result<ShipmentDto>> Handle(GetShipmentByOrderIdQuery request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure<ShipmentDto>(orderIdResult.Error);

        var shipment = await shipmentRepository.GetByOrderIdAsync(orderIdResult.Value, cancellationToken);
        if (shipment is null)
            return Result.Failure<ShipmentDto>("Shipment not found for this order.", ErrorType.NotFound);

        return Result.Success(ShipmentMapper.ToDto(shipment));
    }
}
