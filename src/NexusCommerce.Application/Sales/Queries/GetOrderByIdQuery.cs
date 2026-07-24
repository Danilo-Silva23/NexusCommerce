using MediatR;
using NexusCommerce.Application.Sales.DTOs;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Sales.Queries;

public sealed record GetOrderByIdQuery(Guid OrderId) : IRequest<Result<OrderDto>>;
