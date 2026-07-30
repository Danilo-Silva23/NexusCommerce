using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Shipping.Commands;

public sealed record DispatchShipmentCommand(Guid ShipmentId, string Carrier, string TrackingCode) : IRequest<Result>;
