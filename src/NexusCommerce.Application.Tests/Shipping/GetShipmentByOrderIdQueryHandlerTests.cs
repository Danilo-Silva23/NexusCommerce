using FluentAssertions;
using NexusCommerce.Application.Shipping.Queries;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Application.Tests.Shipping;

public class GetShipmentByOrderIdQueryHandlerTests
{
    private static Address ValidAddress() =>
        Address.Create("Rua Augusta", "100", "Consolação", "São Paulo", "SP", "01305000").Value;

    [Fact]
    public async Task Handle_WhenExists_ShouldReturnDto()
    {
        var shipmentRepo = new FakeShipmentRepository();
        var orderId = OrderId.New();
        var shipment = Shipment.Create(orderId, ValidAddress(), 2m).Value;
        shipmentRepo.Seed(shipment);

        var handler = new GetShipmentByOrderIdQueryHandler(shipmentRepo);
        var result = await handler.Handle(new GetShipmentByOrderIdQuery(orderId.Value), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.WeightKg.Should().Be(2m);
    }

    [Fact]
    public async Task Handle_WhenNotFound_ShouldReturnFailure()
    {
        var shipmentRepo = new FakeShipmentRepository();

        var handler = new GetShipmentByOrderIdQueryHandler(shipmentRepo);
        var result = await handler.Handle(new GetShipmentByOrderIdQuery(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Shipment not found for this order.");
    }
}
