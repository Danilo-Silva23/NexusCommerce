using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Sales;

public sealed class Order : AggregateRoot<OrderId>
{
    public CustomerId CustomerId { get; private set; } = null!;
    public OrderStatus Status { get; private set; }
    public Money Total { get; private set; } = null!;
    public Address ShippingAddress { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public DateTime? ConfirmedAt { get; private set; }

    private readonly List<OrderItem> _items = new();
    public IReadOnlyList<OrderItem> Items => _items.AsReadOnly();

    private Order() { }

    private Order(OrderId id, CustomerId customerId, Address shippingAddress) : base(id)
    {
        CustomerId = customerId;
        ShippingAddress = shippingAddress;
        Status = OrderStatus.Pending;
        Total = MoneyFactory.Create(0m).Value;
        CreatedAt = DateTime.UtcNow;
    }

    public static Order Create(CustomerId customerId, Address shippingAddress)
    {
        var order = new Order(OrderId.New(), customerId, shippingAddress);
        order.AddDomainEvent(new OrderCreatedEvent(order.Id, customerId, order.Total));
        return order;
    }

    public Result AddItem(ProductId productId, string productName, Money unitPrice, Quantity quantity)
    {
        if (Status != OrderStatus.Pending)
            return Result.Failure("Only pending orders can be modified.");

        var existingItem = _items.FirstOrDefault(i => i.ProductId == productId);

        if (existingItem is not null)
        {
            var increaseResult = existingItem.IncreaseQuantity(quantity);
            if (increaseResult.IsFailure)
                return increaseResult;
        }
        else
        {
            var itemResult = OrderItem.Create(Id, productId, productName, unitPrice, quantity);
            if (itemResult.IsFailure)
                return Result.Failure(itemResult.Error);

            _items.Add(itemResult.Value);
            AddDomainEvent(new OrderItemAddedEvent(Id, productId, quantity, unitPrice));
        }

        CalculateTotal();
        return Result.Success();
    }

    public void CalculateTotal()
    {
        Total = _items.Count == 0
            ? MoneyFactory.Create(0m, Total.Currency).Value
            : _items.Aggregate(
                MoneyFactory.Create(0m, _items[0].UnitPrice.Currency).Value,
                (accumulated, item) => accumulated + item.Subtotal);
    }

    public Result Confirm()
    {
        if (Status != OrderStatus.Pending)
            return Result.Failure("Only pending orders can be confirmed.");

        if (_items.Count == 0)
            return Result.Failure("Cannot confirm order without items.");

        Status = OrderStatus.Confirmed;
        ConfirmedAt = DateTime.UtcNow;

        AddDomainEvent(new OrderConfirmedEvent(Id, ConfirmedAt.Value));

        return Result.Success();
    }

    public Result Cancel(string reason)
    {
        if (Status is not (OrderStatus.Pending or OrderStatus.Confirmed))
            return Result.Failure($"Cannot cancel order with status {Status}.");

        if (string.IsNullOrWhiteSpace(reason))
            return Result.Failure("Cancellation reason is required.");

        Status = OrderStatus.Cancelled;

        AddDomainEvent(new OrderCancelledEvent(Id, reason, DateTime.UtcNow));

        return Result.Success();
    }
}
