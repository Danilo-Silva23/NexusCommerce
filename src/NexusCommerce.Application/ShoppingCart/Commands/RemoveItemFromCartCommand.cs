using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.ShoppingCart.Commands;

public sealed record RemoveItemFromCartCommand(Guid CartId, Guid ProductId) : IRequest<Result>;
