using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Shipping.Commands;

public sealed record MarkShipmentInTransitCommand(Guid ShipmentId) : IRequest<Result>;
