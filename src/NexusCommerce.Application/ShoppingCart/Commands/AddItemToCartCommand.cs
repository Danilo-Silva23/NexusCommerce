using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.ShoppingCart.Commands;

public sealed record AddItemToCartCommand(Guid CustomerId, Guid ProductId, int Quantity) : IRequest<Result<Guid>>;
