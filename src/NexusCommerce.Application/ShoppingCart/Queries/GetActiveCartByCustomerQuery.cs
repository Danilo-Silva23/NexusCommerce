using MediatR;
using NexusCommerce.Application.ShoppingCart.DTOs;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.ShoppingCart.Queries;

public sealed record GetActiveCartByCustomerQuery(Guid CustomerId) : IRequest<Result<CartDto>>;
