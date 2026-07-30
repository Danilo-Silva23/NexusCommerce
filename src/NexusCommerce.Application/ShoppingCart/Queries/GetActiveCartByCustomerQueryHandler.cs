using MediatR;
using NexusCommerce.Application.ShoppingCart.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ShoppingCart;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.ShoppingCart.Queries;

public sealed class GetActiveCartByCustomerQueryHandler(ICartRepository cartRepository)
    : IRequestHandler<GetActiveCartByCustomerQuery, Result<CartDto>>
{
    public async Task<Result<CartDto>> Handle(GetActiveCartByCustomerQuery request, CancellationToken cancellationToken)
    {
        var customerIdResult = CustomerId.Create(request.CustomerId);
        if (customerIdResult.IsFailure)
            return Result.Failure<CartDto>(customerIdResult.Error);

        var cart = await cartRepository.GetActiveByCustomerAsync(customerIdResult.Value, cancellationToken);
        if (cart is null)
            return Result.Failure<CartDto>("No active cart found for this customer.", ErrorType.NotFound);

        return Result.Success(CartMapper.ToDto(cart));
    }
}
