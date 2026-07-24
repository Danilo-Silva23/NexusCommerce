using FluentAssertions;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.ShoppingCart;
using NexusCommerce.Domain.Tests.Common;
using Xunit;

namespace NexusCommerce.Domain.Tests.ShoppingCart;

public class CartTests
{
    [Fact]
    public void Create_ShouldInitializeAsActiveWithExpiration()
    {
        var cart = Cart.Create(TestBuilders.ValidCustomerId());

        cart.Status.Should().Be(CartStatus.Active);
        cart.ExpiresAt.Should().BeAfter(cart.CreatedAt);
        cart.Items.Should().BeEmpty();
    }

    [Fact]
    public void Create_ShouldRaiseCartCreatedEvent()
    {
        var customerId = TestBuilders.ValidCustomerId();

        var cart = Cart.Create(customerId);

        var domainEvent = cart.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<CartCreatedEvent>().Subject;
        domainEvent.CartId.Should().Be(cart.Id);
        domainEvent.CustomerId.Should().Be(customerId);
    }

    [Fact]
    public void Create_WithCustomTtl_ShouldRespectExpiration()
    {
        var ttl = TimeSpan.FromMinutes(30);

        var cart = Cart.Create(TestBuilders.ValidCustomerId(), ttl);

        cart.ExpiresAt.Should().BeCloseTo(cart.CreatedAt.Add(ttl), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void AddItem_NewProduct_ShouldAddItemAndRaiseEvent()
    {
        var cart = Cart.Create(TestBuilders.ValidCustomerId());
        var productId = TestBuilders.ValidProductId();

        var result = cart.AddItem(productId, "Fone Bluetooth", TestBuilders.ValidMoney(80m), TestBuilders.ValidQuantity(2));

        result.IsSuccess.Should().BeTrue();
        cart.Items.Should().ContainSingle(i => i.ProductId == productId && i.Quantity.Value == 2);
        cart.DomainEvents.Should().Contain(e => e is CartItemAddedEvent);
    }

    [Fact]
    public void AddItem_ExistingProduct_ShouldIncreaseQuantity()
    {
        var cart = Cart.Create(TestBuilders.ValidCustomerId());
        var productId = TestBuilders.ValidProductId();
        var unitPrice = TestBuilders.ValidMoney(80m);

        cart.AddItem(productId, "Fone Bluetooth", unitPrice, TestBuilders.ValidQuantity(2));
        cart.AddItem(productId, "Fone Bluetooth", unitPrice, TestBuilders.ValidQuantity(3));

        cart.Items.Should().ContainSingle();
        cart.Items.Single().Quantity.Value.Should().Be(5);
    }

    [Fact]
    public void Total_ShouldSumAllItemSubtotals()
    {
        var cart = Cart.Create(TestBuilders.ValidCustomerId());
        cart.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(50m), TestBuilders.ValidQuantity(2));
        cart.AddItem(TestBuilders.ValidProductId(), "Item B", TestBuilders.ValidMoney(30m), TestBuilders.ValidQuantity(1));

        cart.Total.Amount.Should().Be(130m);
    }

    [Fact]
    public void RemoveItem_WhenExists_ShouldRemoveAndRaiseEvent()
    {
        var cart = Cart.Create(TestBuilders.ValidCustomerId());
        var productId = TestBuilders.ValidProductId();
        cart.AddItem(productId, "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());

        var result = cart.RemoveItem(productId);

        result.IsSuccess.Should().BeTrue();
        cart.Items.Should().BeEmpty();
        cart.DomainEvents.Should().Contain(e => e is CartItemRemovedEvent);
    }

    [Fact]
    public void RemoveItem_WhenNotFound_ShouldReturnFailure()
    {
        var cart = Cart.Create(TestBuilders.ValidCustomerId());

        var result = cart.RemoveItem(TestBuilders.ValidProductId());

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Item not found in cart.");
    }

    [Fact]
    public void UpdateItemQuantity_ShouldSetAbsoluteValue()
    {
        var cart = Cart.Create(TestBuilders.ValidCustomerId());
        var productId = TestBuilders.ValidProductId();
        cart.AddItem(productId, "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity(5));

        var result = cart.UpdateItemQuantity(productId, TestBuilders.ValidQuantity(1));

        result.IsSuccess.Should().BeTrue();
        cart.Items.Single().Quantity.Value.Should().Be(1);
    }

    [Fact]
    public void Clear_ShouldRemoveAllItems()
    {
        var cart = Cart.Create(TestBuilders.ValidCustomerId());
        cart.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());

        var result = cart.Clear();

        result.IsSuccess.Should().BeTrue();
        cart.Items.Should().BeEmpty();
    }

    [Fact]
    public void MarkAsConverted_WithItems_ShouldSucceedAndRaiseEvent()
    {
        var cart = Cart.Create(TestBuilders.ValidCustomerId());
        cart.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());

        var result = cart.MarkAsConverted();

        result.IsSuccess.Should().BeTrue();
        cart.Status.Should().Be(CartStatus.Converted);
        cart.DomainEvents.Should().Contain(e => e is CartConvertedToOrderEvent);
    }

    [Fact]
    public void MarkAsConverted_WhenEmpty_ShouldReturnFailure()
    {
        var cart = Cart.Create(TestBuilders.ValidCustomerId());

        var result = cart.MarkAsConverted();

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot convert an empty cart into an order.");
    }

    [Fact]
    public void AddItem_AfterConverted_ShouldReturnFailure()
    {
        var cart = Cart.Create(TestBuilders.ValidCustomerId());
        cart.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());
        cart.MarkAsConverted();

        var result = cart.AddItem(TestBuilders.ValidProductId(), "Item B", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void MarkAsExpired_WhenActive_ShouldSucceedAndRaiseEvent()
    {
        var cart = Cart.Create(TestBuilders.ValidCustomerId());

        var result = cart.MarkAsExpired();

        result.IsSuccess.Should().BeTrue();
        cart.Status.Should().Be(CartStatus.Expired);
        cart.IsExpired().Should().BeTrue();
        cart.DomainEvents.Should().Contain(e => e is CartExpiredEvent);
    }

    [Fact]
    public void AddItem_WhenExpiredByTtl_ShouldReturnFailure()
    {
        var cart = Cart.Create(TestBuilders.ValidCustomerId(), TimeSpan.FromMilliseconds(1));
        Thread.Sleep(10);

        var result = cart.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot modify an expired cart.");
    }
}
