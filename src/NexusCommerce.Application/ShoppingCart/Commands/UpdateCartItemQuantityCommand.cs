using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.ShoppingCart.Commands;

public sealed record UpdateCartItemQuantityCommand(Guid CartId, Guid ProductId, int Quantity) : IRequest<Result>;
