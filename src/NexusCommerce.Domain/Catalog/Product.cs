using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Catalog;

public sealed class Product : AggregateRoot<ProductId>
{
    public string Name { get; private set; } = string.Empty;
    public Money Price { get; private set; } = null!;
    public Inventory Inventory { get; private set; } = null!;
    public bool IsActive { get; private set; }

    private Product() { }

    private Product(ProductId id, string name, Money price, Inventory inventory) : base(id)
    {
        Name = name;
        Price = price;
        Inventory = inventory;
        IsActive = true;
    }

    public static Result<Product> Create(string name, Money price, int initialStock)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Result.Failure<Product>("Product name is required.");

        if (name.Length is < 2 or > 200)
            return Result.Failure<Product>("Product name must be between 2 and 200 characters.");

        var productId = ProductId.New();

        var inventoryResult = Inventory.Create(productId, initialStock);
        if (inventoryResult.IsFailure)
            return Result.Failure<Product>(inventoryResult.Error);

        return Result.Success(new Product(productId, name.Trim(), price, inventoryResult.Value));
    }

    public Result ChangePrice(Money newPrice)
    {
        if (!IsActive)
            return Result.Failure("Cannot change price of an inactive product.");

        Price = newPrice;
        return Result.Success();
    }

    public Result ReserveStock(OrderId orderId, Quantity quantity)
    {
        if (!IsActive)
            return Result.Failure("Cannot reserve stock for an inactive product.");

        var reserveResult = Inventory.Reserve(quantity);
        if (reserveResult.IsFailure)
            return reserveResult;

        AddDomainEvent(new ProductStockReservedEvent(Id, orderId, quantity));

        if (Inventory.AvailableQuantity == 0)
            AddDomainEvent(new ProductStockDepletedEvent(Id, DateTime.UtcNow));

        return Result.Success();
    }

    public Result ReleaseStock(OrderId orderId, Quantity quantity)
    {
        var releaseResult = Inventory.Release(quantity);
        if (releaseResult.IsFailure)
            return releaseResult;

        AddDomainEvent(new ProductStockReleasedEvent(Id, orderId, quantity));
        return Result.Success();
    }

    public Result CommitReservedStock(Quantity quantity) => Inventory.Commit(quantity);

    public Result Deactivate()
    {
        if (!IsActive)
            return Result.Failure("Product is already inactive.");

        IsActive = false;
        return Result.Success();
    }
}
