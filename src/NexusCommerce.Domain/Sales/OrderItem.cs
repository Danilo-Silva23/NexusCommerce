using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Sales;

public sealed class OrderItem : Entity<Guid>
{
    public OrderId OrderId { get; private set; } = null!;
    public ProductId ProductId { get; private set; } = null!;
    public string ProductName { get; private set; } = string.Empty;
    public Money UnitPrice { get; private set; } = null!;
    public Quantity Quantity { get; private set; } = null!;

    public Money Subtotal => UnitPrice * Quantity.Value;

    private OrderItem() { }

    private OrderItem(OrderId orderId, ProductId productId, string productName, Money unitPrice, Quantity quantity)
        : base(Guid.NewGuid())
    {
        OrderId = orderId;
        ProductId = productId;
        ProductName = productName;
        UnitPrice = unitPrice;
        Quantity = quantity;
    }

    internal static Result<OrderItem> Create(OrderId orderId, ProductId productId, string productName, Money unitPrice, Quantity quantity)
    {
        if (string.IsNullOrWhiteSpace(productName))
            return Result.Failure<OrderItem>("Product name is required.");

        if (productName.Length > 200)
            return Result.Failure<OrderItem>("Product name exceeds maximum length of 200 characters.");

        return Result.Success(new OrderItem(orderId, productId, productName, unitPrice, quantity));
    }

    internal Result IncreaseQuantity(Quantity amount)
    {
        var newQuantityResult = Quantity.Add(amount);
        if (newQuantityResult.IsFailure)
            return Result.Failure(newQuantityResult.Error);

        Quantity = newQuantityResult.Value;
        return Result.Success();
    }
}
