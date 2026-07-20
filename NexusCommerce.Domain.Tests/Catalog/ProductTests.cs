using FluentAssertions;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Tests.Common;
using Xunit;

namespace NexusCommerce.Domain.Tests.Catalog;

public class ProductTests
{
    [Fact]
    public void Create_WithValidData_ShouldSucceed()
    {
        var result = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10);

        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be("Mouse Gamer");
        result.Value.IsActive.Should().BeTrue();
        result.Value.Inventory.QuantityOnHand.Should().Be(10);
        result.Value.Inventory.AvailableQuantity.Should().Be(10);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("A")]
    public void Create_WithInvalidName_ShouldReturnFailure(string invalidName)
    {
        var result = Product.Create(invalidName, TestBuilders.ValidMoney(), 10);

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Create_WithNameExceedingMaxLength_ShouldReturnFailure()
    {
        var longName = new string('A', 201);

        var result = Product.Create(longName, TestBuilders.ValidMoney(), 10);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Product name must be between 2 and 200 characters.");
    }

    [Fact]
    public void Create_WithNegativeInitialStock_ShouldReturnFailure()
    {
        var result = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(), -1);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Initial stock quantity cannot be negative.");
    }

    [Fact]
    public void ChangePrice_WhenActive_ShouldSucceed()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;

        var result = product.ChangePrice(TestBuilders.ValidMoney(180m));

        result.IsSuccess.Should().BeTrue();
        product.Price.Amount.Should().Be(180m);
    }

    [Fact]
    public void ChangePrice_WhenInactive_ShouldReturnFailure()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;
        product.Deactivate();

        var result = product.ChangePrice(TestBuilders.ValidMoney(180m));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot change price of an inactive product.");
    }

    [Fact]
    public void ReserveStock_WithSufficientStock_ShouldSucceedAndRaiseEvent()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;

        var result = product.ReserveStock(TestBuilders.ValidOrderId(), TestBuilders.ValidQuantity(4));

        result.IsSuccess.Should().BeTrue();
        product.Inventory.QuantityReserved.Should().Be(4);
        product.Inventory.AvailableQuantity.Should().Be(6);
        product.DomainEvents.Should().Contain(e => e is ProductStockReservedEvent);
    }

    [Fact]
    public void ReserveStock_WithInsufficientStock_ShouldReturnFailure()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 3).Value;

        var result = product.ReserveStock(TestBuilders.ValidOrderId(), TestBuilders.ValidQuantity(5));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Insufficient stock available for reservation.");
    }

    [Fact]
    public void ReserveStock_WhenInactive_ShouldReturnFailure()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;
        product.Deactivate();

        var result = product.ReserveStock(TestBuilders.ValidOrderId(), TestBuilders.ValidQuantity(1));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot reserve stock for an inactive product.");
    }

    [Fact]
    public void ReserveStock_DepletingAllAvailableStock_ShouldRaiseStockDepletedEvent()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 5).Value;

        product.ReserveStock(TestBuilders.ValidOrderId(), TestBuilders.ValidQuantity(5));

        product.DomainEvents.Should().Contain(e => e is ProductStockDepletedEvent);
    }

    [Fact]
    public void ReleaseStock_ShouldReduceReservedQuantityAndRaiseEvent()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;
        var orderId = TestBuilders.ValidOrderId();
        product.ReserveStock(orderId, TestBuilders.ValidQuantity(4));

        var result = product.ReleaseStock(orderId, TestBuilders.ValidQuantity(4));

        result.IsSuccess.Should().BeTrue();
        product.Inventory.QuantityReserved.Should().Be(0);
        product.Inventory.AvailableQuantity.Should().Be(10);
        product.DomainEvents.Should().Contain(e => e is ProductStockReleasedEvent);
    }

    [Fact]
    public void ReleaseStock_MoreThanReserved_ShouldReturnFailure()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;
        var orderId = TestBuilders.ValidOrderId();
        product.ReserveStock(orderId, TestBuilders.ValidQuantity(2));

        var result = product.ReleaseStock(orderId, TestBuilders.ValidQuantity(3));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot release more stock than currently reserved.");
    }

    [Fact]
    public void CommitReservedStock_ShouldReduceOnHandAndReservedQuantities()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;
        product.ReserveStock(TestBuilders.ValidOrderId(), TestBuilders.ValidQuantity(4));

        var result = product.CommitReservedStock(TestBuilders.ValidQuantity(4));

        result.IsSuccess.Should().BeTrue();
        product.Inventory.QuantityOnHand.Should().Be(6);
        product.Inventory.QuantityReserved.Should().Be(0);
    }

    [Fact]
    public void CommitReservedStock_MoreThanReserved_ShouldReturnFailure()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;
        product.ReserveStock(TestBuilders.ValidOrderId(), TestBuilders.ValidQuantity(2));

        var result = product.CommitReservedStock(TestBuilders.ValidQuantity(3));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot commit more stock than currently reserved.");
    }

    [Fact]
    public void Deactivate_WhenActive_ShouldSucceed()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;

        var result = product.Deactivate();

        result.IsSuccess.Should().BeTrue();
        product.IsActive.Should().BeFalse();
    }

    [Fact]
    public void Deactivate_WhenAlreadyInactive_ShouldReturnFailure()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;
        product.Deactivate();

        var result = product.Deactivate();

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Product is already inactive.");
    }
}
