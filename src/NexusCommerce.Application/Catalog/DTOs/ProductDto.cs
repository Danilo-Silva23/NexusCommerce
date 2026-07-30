using NexusCommerce.Domain.Catalog;

namespace NexusCommerce.Application.Catalog.DTOs;

public sealed record ProductDto(
    Guid Id,
    string Name,
    decimal Price,
    string Currency,
    bool IsActive,
    int QuantityOnHand,
    int QuantityReserved,
    int AvailableQuantity
);

internal static class ProductMapper
{
    public static ProductDto ToDto(Product product) => new(
        product.Id.Value,
        product.Name,
        product.Price.Amount,
        product.Price.Currency,
        product.IsActive,
        product.Inventory.QuantityOnHand,
        product.Inventory.QuantityReserved,
        product.Inventory.AvailableQuantity);
}
