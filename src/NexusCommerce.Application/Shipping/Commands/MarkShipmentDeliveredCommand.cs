using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Shipping.Commands;

public sealed record MarkShipmentDeliveredCommand(Guid ShipmentId) : IRequest<Result>;
