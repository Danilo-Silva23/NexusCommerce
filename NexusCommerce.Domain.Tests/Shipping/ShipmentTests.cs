using FluentAssertions;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.Tests.Common;
using Xunit;

namespace NexusCommerce.Domain.Tests.Shipping;

public class ShipmentTests
{
    [Fact]
    public void Create_WithValidData_ShouldInitializeAsPendingAndRaiseEvent()
    {
        var orderId = TestBuilders.ValidOrderId();

        var result = Shipment.Create(orderId, TestBuilders.ValidAddress(), 2.5m);

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(ShipmentStatus.Pending);
        result.Value.OrderId.Should().Be(orderId);
        result.Value.DomainEvents.Should().ContainSingle(e => e is ShipmentCreatedEvent);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNonPositiveWeight_ShouldReturnFailure(decimal weight)
    {
        var result = Shipment.Create(TestBuilders.ValidOrderId(), TestBuilders.ValidAddress(), weight);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Weight must be greater than zero.");
    }

    [Fact]
    public void Create_WithWeightAboveMaximum_ShouldReturnFailure()
    {
        var result = Shipment.Create(TestBuilders.ValidOrderId(), TestBuilders.ValidAddress(), 1001m);

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Dispatch_WhenPending_ShouldSucceedAndRaiseEvent()
    {
        var shipment = Shipment.Create(TestBuilders.ValidOrderId(), TestBuilders.ValidAddress(), 2m).Value;

        var result = shipment.Dispatch("Correios", "BR123456789");

        result.IsSuccess.Should().BeTrue();
        shipment.Status.Should().Be(ShipmentStatus.Dispatched);
        shipment.TrackingCode.Should().Be("BR123456789");
        shipment.DomainEvents.Should().Contain(e => e is ShipmentDispatchedEvent);
    }

    [Fact]
    public void Dispatch_WhenAlreadyDispatched_ShouldReturnFailure()
    {
        var shipment = Shipment.Create(TestBuilders.ValidOrderId(), TestBuilders.ValidAddress(), 2m).Value;
        shipment.Dispatch("Correios", "BR123456789");

        var result = shipment.Dispatch("Sedex", "BR999999999");

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Dispatch_WithEmptyTrackingCode_ShouldReturnFailure()
    {
        var shipment = Shipment.Create(TestBuilders.ValidOrderId(), TestBuilders.ValidAddress(), 2m).Value;

        var result = shipment.Dispatch("Correios", string.Empty);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Tracking code is required.");
    }

    [Fact]
    public void MarkInTransit_WhenDispatched_ShouldSucceedAndRaiseEvent()
    {
        var shipment = Shipment.Create(TestBuilders.ValidOrderId(), TestBuilders.ValidAddress(), 2m).Value;
        shipment.Dispatch("Correios", "BR123456789");

        var result = shipment.MarkInTransit();

        result.IsSuccess.Should().BeTrue();
        shipment.Status.Should().Be(ShipmentStatus.InTransit);
        shipment.DomainEvents.Should().Contain(e => e is ShipmentInTransitEvent);
    }

    [Fact]
    public void MarkInTransit_WhenPending_ShouldReturnFailure()
    {
        var shipment = Shipment.Create(TestBuilders.ValidOrderId(), TestBuilders.ValidAddress(), 2m).Value;

        var result = shipment.MarkInTransit();

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void MarkAsDelivered_WhenInTransit_ShouldSucceedAndRaiseEvent()
    {
        var shipment = Shipment.Create(TestBuilders.ValidOrderId(), TestBuilders.ValidAddress(), 2m).Value;
        shipment.Dispatch("Correios", "BR123456789");
        shipment.MarkInTransit();

        var result = shipment.MarkAsDelivered();

        result.IsSuccess.Should().BeTrue();
        shipment.Status.Should().Be(ShipmentStatus.Delivered);
        shipment.DeliveredAt.Should().NotBeNull();
        shipment.DomainEvents.Should().Contain(e => e is ShipmentDeliveredEvent);
    }

    [Fact]
    public void MarkAsDelivered_WhenPending_ShouldReturnFailure()
    {
        var shipment = Shipment.Create(TestBuilders.ValidOrderId(), TestBuilders.ValidAddress(), 2m).Value;

        var result = shipment.MarkAsDelivered();

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void MarkAsFailed_WhenDispatched_ShouldSucceedAndRaiseEvent()
    {
        var shipment = Shipment.Create(TestBuilders.ValidOrderId(), TestBuilders.ValidAddress(), 2m).Value;
        shipment.Dispatch("Correios", "BR123456789");

        var result = shipment.MarkAsFailed("Endereço não localizado");

        result.IsSuccess.Should().BeTrue();
        shipment.Status.Should().Be(ShipmentStatus.Failed);
        shipment.FailureReason.Should().Be("Endereço não localizado");
        shipment.DomainEvents.Should().Contain(e => e is ShipmentFailedEvent);
    }

    [Fact]
    public void MarkAsFailed_WhenAlreadyDelivered_ShouldReturnFailure()
    {
        var shipment = Shipment.Create(TestBuilders.ValidOrderId(), TestBuilders.ValidAddress(), 2m).Value;
        shipment.Dispatch("Correios", "BR123456789");
        shipment.MarkInTransit();
        shipment.MarkAsDelivered();

        var result = shipment.MarkAsFailed("Tentativa tardia");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot fail a shipment that has already been delivered.");
    }

    [Fact]
    public void MarkAsFailed_WithEmptyReason_ShouldReturnFailure()
    {
        var shipment = Shipment.Create(TestBuilders.ValidOrderId(), TestBuilders.ValidAddress(), 2m).Value;
        shipment.Dispatch("Correios", "BR123456789");

        var result = shipment.MarkAsFailed(string.Empty);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Failure reason is required.");
    }
}
