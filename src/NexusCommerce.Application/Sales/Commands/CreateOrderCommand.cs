using MediatR;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Sales.Commands;

public sealed record OrderItemRequest(Guid ProductId, int Quantity);

public sealed record CreateOrderCommand(
    Guid CustomerId,
    Address ShippingAddress,
    IReadOnlyList<OrderItemRequest> Items
) : IRequest<Result<Guid>>;
