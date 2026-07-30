using MediatR;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Shipping.Commands;

public sealed record CreateShipmentCommand(Guid OrderId, Address DeliveryAddress, decimal WeightKg) : IRequest<Result<Guid>>;
