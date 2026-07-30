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

        var product = new Product(productId, name.Trim(), price, inventoryResult.Value);
        product.AddDomainEvent(new ProductRegisteredEvent(product.Id, product.Name, product.Price));

        return Result.Success(product);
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

    /// <summary>
    /// Aumenta o estoque disponível (ex: chegada de novo lote do fornecedor).
    /// Antes desta adição não existia NENHUM caminho público para repor
    /// estoque — Inventory.Replenish era internal e Product não expunha
    /// wrapper público.
    /// </summary>
    public Result ReplenishStock(int amount)
    {
        if (!IsActive)
            return Result.Failure("Cannot replenish stock for an inactive product.");

        if (amount <= 0)
            return Result.Failure("Replenish amount must be greater than zero.");

        Inventory.Replenish(amount);
        AddDomainEvent(new ProductStockReplenishedEvent(Id, amount));

        return Result.Success();
    }

    public Result Deactivate()
    {
        if (!IsActive)
            return Result.Failure("Product is already inactive.");

        IsActive = false;
        return Result.Success();
    }
}
