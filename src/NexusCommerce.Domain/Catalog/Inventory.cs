using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Catalog;

public sealed class Inventory : Entity<Guid>
{
    public ProductId ProductId { get; private set; } = null!;
    public int QuantityOnHand { get; private set; }
    public int QuantityReserved { get; private set; }

    public int AvailableQuantity => QuantityOnHand - QuantityReserved;

    private Inventory() { }

    private Inventory(ProductId productId, int quantityOnHand) : base(Guid.NewGuid())
    {
        ProductId = productId;
        QuantityOnHand = quantityOnHand;
        QuantityReserved = 0;
    }

    internal static Result<Inventory> Create(ProductId productId, int quantityOnHand)
    {
        if (quantityOnHand < 0)
            return Result.Failure<Inventory>("Initial stock quantity cannot be negative.");

        return Result.Success(new Inventory(productId, quantityOnHand));
    }

    internal Result Reserve(Quantity quantity)
    {
        if (quantity.Value > AvailableQuantity)
            return Result.Failure("Insufficient stock available for reservation.");

        QuantityReserved += quantity.Value;
        return Result.Success();
    }

    internal Result Release(Quantity quantity)
    {
        if (quantity.Value > QuantityReserved)
            return Result.Failure("Cannot release more stock than currently reserved.");

        QuantityReserved -= quantity.Value;
        return Result.Success();
    }

    internal Result Commit(Quantity quantity)
    {
        if (quantity.Value > QuantityReserved)
            return Result.Failure("Cannot commit more stock than currently reserved.");

        QuantityReserved -= quantity.Value;
        QuantityOnHand -= quantity.Value;
        return Result.Success();
    }

    internal void Replenish(int amount) => QuantityOnHand += amount;
}
