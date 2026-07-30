using MediatR;
using NexusCommerce.Application.Shipping.DTOs;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Shipping.Queries;

public sealed record GetShipmentByOrderIdQuery(Guid OrderId) : IRequest<Result<ShipmentDto>>;
