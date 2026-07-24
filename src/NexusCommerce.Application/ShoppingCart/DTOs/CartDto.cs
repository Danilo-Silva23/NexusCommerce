using NexusCommerce.Domain.ShoppingCart;

namespace NexusCommerce.Application.ShoppingCart.DTOs;

public sealed record CartItemDto(
    Guid ProductId,
    string ProductName,
    decimal UnitPrice,
    string Currency,
    int Quantity,
    decimal Subtotal
);

public sealed record CartDto(
    Guid Id,
    Guid CustomerId,
    string Status,
    decimal TotalAmount,
    string Currency,
    DateTime CreatedAt,
    DateTime ExpiresAt,
    IReadOnlyList<CartItemDto> Items
);

internal static class CartMapper
{
    public static CartDto ToDto(Cart cart) => new(
        cart.Id.Value,
        cart.CustomerId.Value,
        cart.Status.ToString(),
        cart.Total.Amount,
        cart.Total.Currency,
        cart.CreatedAt,
        cart.ExpiresAt,
        cart.Items
            .Select(item => new CartItemDto(
                item.ProductId.Value,
                item.ProductName,
                item.UnitPrice.Amount,
                item.UnitPrice.Currency,
                item.Quantity.Value,
                item.Subtotal.Amount))
            .ToList());
}
