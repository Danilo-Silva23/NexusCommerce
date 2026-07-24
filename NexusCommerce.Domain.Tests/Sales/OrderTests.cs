using FluentAssertions;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.Tests.Common;
using Xunit;

namespace NexusCommerce.Domain.Tests.Sales;

public class OrderTests
{
    [Fact]
    public void Create_ShouldInitializeAsPendingWithZeroTotal()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());

        order.Status.Should().Be(OrderStatus.Pending);
        order.Total.IsZero().Should().BeTrue();
        order.Items.Should().BeEmpty();
    }

    [Fact]
    public void Create_ShouldRaiseOrderCreatedEvent()
    {
        var customerId = TestBuilders.ValidCustomerId();

        var order = Order.Create(customerId, TestBuilders.ValidAddress());

        var domainEvent = order.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<OrderCreatedEvent>().Subject;
        domainEvent.OrderId.Should().Be(order.Id);
        domainEvent.CustomerId.Should().Be(customerId);
    }

    [Fact]
    public void AddItem_NewProduct_ShouldAddItemAndRaiseEvent()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        var productId = TestBuilders.ValidProductId();

        var result = order.AddItem(productId, "Teclado Mecânico", TestBuilders.ValidMoney(50m), TestBuilders.ValidQuantity(2));

        result.IsSuccess.Should().BeTrue();
        order.Items.Should().ContainSingle(i => i.ProductId == productId && i.Quantity.Value == 2);
        order.DomainEvents.Should().Contain(e => e is OrderItemAddedEvent);
    }

    [Fact]
    public void AddItem_ExistingProduct_ShouldIncreaseQuantityWithoutDuplicating()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        var productId = TestBuilders.ValidProductId();
        var unitPrice = TestBuilders.ValidMoney(50m);

        order.AddItem(productId, "Teclado Mecânico", unitPrice, TestBuilders.ValidQuantity(2));
        var result = order.AddItem(productId, "Teclado Mecânico", unitPrice, TestBuilders.ValidQuantity(3));

        result.IsSuccess.Should().BeTrue();
        order.Items.Should().ContainSingle();
        order.Items.Single().Quantity.Value.Should().Be(5);
    }

    [Fact]
    public void AddItem_ExistingProduct_ShouldRaiseQuantityUpdatedEvent()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        var productId = TestBuilders.ValidProductId();
        var unitPrice = TestBuilders.ValidMoney(50m);

        order.AddItem(productId, "Teclado Mecânico", unitPrice, TestBuilders.ValidQuantity(2));
        order.AddItem(productId, "Teclado Mecânico", unitPrice, TestBuilders.ValidQuantity(3));

        order.DomainEvents.Should().Contain(e => e is OrderItemQuantityUpdatedEvent);
    }

    [Fact]
    public void AddItem_ShouldRecalculateTotal()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());

        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(50m), TestBuilders.ValidQuantity(2));

        order.Total.Amount.Should().Be(100m);
    }

    [Fact]
    public void AddItem_WhenOrderNotPending_ShouldReturnFailure()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());
        order.Confirm();

        var result = order.AddItem(TestBuilders.ValidProductId(), "Item B", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Only pending orders can be modified.");
    }

    [Fact]
    public void ApplyDiscount_WhenPendingWithLowerAmount_ShouldUpdateTotalAndRaiseEvent()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(100m), TestBuilders.ValidQuantity(1));

        var result = order.ApplyDiscount(TestBuilders.ValidMoney(80m));

        result.IsSuccess.Should().BeTrue();
        order.Total.Amount.Should().Be(80m);
        order.DomainEvents.Should().Contain(e => e is OrderDiscountAppliedEvent);
    }

    [Fact]
    public void ApplyDiscount_WithSameAmountAsTotal_ShouldSucceed()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(100m), TestBuilders.ValidQuantity(1));

        var result = order.ApplyDiscount(TestBuilders.ValidMoney(100m));

        result.IsSuccess.Should().BeTrue();
        order.Total.Amount.Should().Be(100m);
    }

    [Fact]
    public void ApplyDiscount_WhenNotPending_ShouldReturnFailure()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(100m), TestBuilders.ValidQuantity(1));
        order.Confirm();

        var result = order.ApplyDiscount(TestBuilders.ValidMoney(80m));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Discount can only be applied to pending orders.");
    }

    [Fact]
    public void ApplyDiscount_WithDifferentCurrency_ShouldReturnFailure()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(100m, "BRL"), TestBuilders.ValidQuantity(1));

        var result = order.ApplyDiscount(TestBuilders.ValidMoney(80m, "USD"));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Discount currency does not match the order currency.");
    }

    [Fact]
    public void ApplyDiscount_WithAmountGreaterThanTotal_ShouldReturnFailure()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(100m), TestBuilders.ValidQuantity(1));

        var result = order.ApplyDiscount(TestBuilders.ValidMoney(150m));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Discounted total cannot be greater than the original total.");
    }

    [Fact]
    public void Confirm_WhenPendingWithItems_ShouldSucceedAndRaiseEvent()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());

        var result = order.Confirm();

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Confirmed);
        order.ConfirmedAt.Should().NotBeNull();
        order.DomainEvents.Should().Contain(e => e is OrderConfirmedEvent);
    }

    [Fact]
    public void Confirm_WithoutItems_ShouldReturnFailure()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());

        var result = order.Confirm();

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot confirm order without items.");
    }

    [Fact]
    public void Confirm_WhenAlreadyConfirmed_ShouldReturnFailure()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());
        order.Confirm();

        var result = order.Confirm();

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Only pending orders can be confirmed.");
    }

    [Theory]
    [InlineData(OrderStatus.Pending)]
    [InlineData(OrderStatus.Confirmed)]
    public void Cancel_WhenPendingOrConfirmed_ShouldSucceedAndRaiseEvent(OrderStatus initialStatus)
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());

        if (initialStatus == OrderStatus.Confirmed)
            order.Confirm();

        var result = order.Cancel("Cliente desistiu da compra");

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cancelled);
        order.DomainEvents.Should().Contain(e => e is OrderCancelledEvent);
    }

    [Fact]
    public void Cancel_WhenAlreadyCancelled_ShouldReturnFailure()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());
        order.Cancel("Motivo inicial");

        var result = order.Cancel("Segunda tentativa");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Cannot cancel order with status {OrderStatus.Cancelled}.");
    }

    [Fact]
    public void Cancel_WithEmptyReason_ShouldReturnFailure()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());

        var result = order.Cancel(string.Empty);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cancellation reason is required.");
    }

    [Fact]
    public void Version_ShouldIncrementOnEachStateChangingOperation()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        var versionAfterCreate = order.Version;

        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());
        var versionAfterAddItem = order.Version;

        order.Confirm();
        var versionAfterConfirm = order.Version;

        versionAfterCreate.Should().Be(1);
        versionAfterAddItem.Should().BeGreaterThan(versionAfterCreate);
        versionAfterConfirm.Should().BeGreaterThan(versionAfterAddItem);
    }
}
