using MediatR;
using NexusCommerce.Application.ShoppingCart.DTOs;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.ShoppingCart.Queries;

public sealed record GetCartByIdQuery(Guid CartId) : IRequest<Result<CartDto>>;
