using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.ShoppingCart.Commands;

public sealed record ClearCartCommand(Guid CartId) : IRequest<Result>;
