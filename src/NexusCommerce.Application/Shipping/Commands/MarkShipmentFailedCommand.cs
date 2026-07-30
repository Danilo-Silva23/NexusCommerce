using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Shipping.Commands;

public sealed record MarkShipmentFailedCommand(Guid ShipmentId, string Reason) : IRequest<Result>;
