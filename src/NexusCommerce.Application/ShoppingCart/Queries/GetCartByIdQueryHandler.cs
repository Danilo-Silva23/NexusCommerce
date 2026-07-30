using MediatR;
using NexusCommerce.Application.ShoppingCart.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ShoppingCart;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.ShoppingCart.Queries;

public sealed class GetCartByIdQueryHandler(ICartRepository cartRepository)
    : IRequestHandler<GetCartByIdQuery, Result<CartDto>>
{
    public async Task<Result<CartDto>> Handle(GetCartByIdQuery request, CancellationToken cancellationToken)
    {
        var cartIdResult = CartId.Create(request.CartId);
        if (cartIdResult.IsFailure)
            return Result.Failure<CartDto>(cartIdResult.Error);

        var cart = await cartRepository.GetByIdAsync(cartIdResult.Value, cancellationToken);
        if (cart is null)
            return Result.Failure<CartDto>("Cart not found.", ErrorType.NotFound);

        return Result.Success(CartMapper.ToDto(cart));
    }
}
