using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Sales.Commands;

public sealed record ConfirmOrderCommand(Guid OrderId) : IRequest<Result>;
