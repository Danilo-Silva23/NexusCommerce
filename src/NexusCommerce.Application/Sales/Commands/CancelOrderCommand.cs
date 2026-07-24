using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Sales.Commands;

public sealed record CancelOrderCommand(Guid OrderId, string Reason) : IRequest<Result>;
