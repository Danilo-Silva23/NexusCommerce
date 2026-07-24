using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.ShoppingCart;

public sealed class Cart : AggregateRoot<CartId>
{
    private static readonly TimeSpan DefaultTtl = TimeSpan.FromDays(7);

    public CustomerId CustomerId { get; private set; } = null!;
    public CartStatus Status { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }

    private readonly List<CartItem> _items = new();
    public IReadOnlyList<CartItem> Items => _items.AsReadOnly();

    /// <summary>
    /// Total é calculado sob demanda (não persistido como snapshot, diferente de Order.Total).
    /// Decisão: o carrinho é estado transitório/descartável (cache/TTL) sem valor contábil —
    /// não há necessidade de "congelar" o total como acontece no agregado Order, que é a
    /// fonte de verdade transacional. Isso também evita recalcular/persistir em toda mutação.
    /// </summary>
    public Money Total => _items.Count == 0
        ? MoneyFactory.Zero()
        : _items.Aggregate(MoneyFactory.Create(0m, _items[0].UnitPrice.Currency).Value, (acc, item) => acc + item.Subtotal);

    private Cart() { }

    private Cart(CartId id, CustomerId customerId, TimeSpan ttl) : base(id)
    {
        CustomerId = customerId;
        Status = CartStatus.Active;
        CreatedAt = DateTime.UtcNow;
        ExpiresAt = CreatedAt.Add(ttl);
    }

    public static Cart Create(CustomerId customerId, TimeSpan? ttl = null)
    {
        var cart = new Cart(CartId.New(), customerId, ttl ?? DefaultTtl);
        cart.AddDomainEvent(new CartCreatedEvent(cart.Id, customerId, cart.ExpiresAt));
        return cart;
    }

    public bool IsExpired() => Status == CartStatus.Expired || DateTime.UtcNow >= ExpiresAt;

    public Result AddItem(ProductId productId, string productName, Money unitPrice, Quantity quantity)
    {
        if (Status != CartStatus.Active)
            return Result.Failure($"Cannot modify a cart with status {Status}.");

        if (IsExpired())
            return Result.Failure("Cannot modify an expired cart.");

        var existingItem = _items.FirstOrDefault(i => i.ProductId == productId);

        if (existingItem is not null)
        {
            var increaseResult = existingItem.IncreaseQuantity(quantity);
            if (increaseResult.IsFailure)
                return increaseResult;

            existingItem.RefreshPriceSnapshot(unitPrice);

            // Fato consumado: a quantidade deste item mudou (não é um item novo).
            AddDomainEvent(new CartItemQuantityUpdatedEvent(Id, productId, existingItem.Quantity));
        }
        else
        {
            var itemResult = CartItem.Create(productId, productName, unitPrice, quantity);
            if (itemResult.IsFailure)
                return Result.Failure(itemResult.Error);

            _items.Add(itemResult.Value);
            AddDomainEvent(new CartItemAddedEvent(Id, productId, quantity));
        }

        return Result.Success();
    }

    public Result RemoveItem(ProductId productId)
    {
        if (Status != CartStatus.Active)
            return Result.Failure($"Cannot modify a cart with status {Status}.");

        var item = _items.FirstOrDefault(i => i.ProductId == productId);
        if (item is null)
            return Result.Failure("Item not found in cart.");

        _items.Remove(item);
        AddDomainEvent(new CartItemRemovedEvent(Id, productId));
        return Result.Success();
    }

    public Result UpdateItemQuantity(ProductId productId, Quantity quantity)
    {
        if (Status != CartStatus.Active)
            return Result.Failure($"Cannot modify a cart with status {Status}.");

        var item = _items.FirstOrDefault(i => i.ProductId == productId);
        if (item is null)
            return Result.Failure("Item not found in cart.");

        item.SetQuantity(quantity);
        return Result.Success();
    }

    public Result Clear()
    {
        if (Status != CartStatus.Active)
            return Result.Failure($"Cannot modify a cart with status {Status}.");

        _items.Clear();
        return Result.Success();
    }

    public Result MarkAsConverted()
    {
        if (Status != CartStatus.Active)
            return Result.Failure($"Only active carts can be converted. Current status: {Status}.");

        if (IsExpired())
            return Result.Failure("Cannot convert an expired cart.");

        if (_items.Count == 0)
            return Result.Failure("Cannot convert an empty cart into an order.");

        Status = CartStatus.Converted;
        AddDomainEvent(new CartConvertedToOrderEvent(Id, CustomerId));
        return Result.Success();
    }

    public Result MarkAsExpired()
    {
        if (Status != CartStatus.Active)
            return Result.Failure("Only active carts can expire.");

        Status = CartStatus.Expired;
        AddDomainEvent(new CartExpiredEvent(Id));
        return Result.Success();
    }
}
