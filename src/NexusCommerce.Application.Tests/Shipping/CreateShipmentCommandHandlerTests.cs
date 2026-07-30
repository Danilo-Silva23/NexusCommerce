using FluentAssertions;
using NexusCommerce.Application.Shipping.Commands;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Application.Tests.Shipping;

public class CreateShipmentCommandHandlerTests
{
    private static Address ValidAddress() =>
        Address.Create("Rua Augusta", "100", "Consolação", "São Paulo", "SP", "01305000").Value;

    [Fact]
    public async Task Handle_WithValidData_ShouldCreateAndPublishEvent()
    {
        var shipmentRepo = new FakeShipmentRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new CreateShipmentCommandHandler(shipmentRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new CreateShipmentCommand(Guid.NewGuid(), ValidAddress(), 2.5m), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        eventPublisher.PublishedEvents.Should().Contain(e => e is ShipmentCreatedEvent);
    }

    [Fact]
    public async Task Handle_WhenShipmentAlreadyExistsForOrder_ShouldReturnFailure()
    {
        var shipmentRepo = new FakeShipmentRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var orderId = OrderId.New();
        var existing = Shipment.Create(orderId, ValidAddress(), 1m).Value;
        shipmentRepo.Seed(existing);

        var handler = new CreateShipmentCommandHandler(shipmentRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new CreateShipmentCommand(orderId.Value, ValidAddress(), 2m), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A shipment already exists for this order.");
    }

    [Fact]
    public async Task Handle_WithInvalidWeight_ShouldReturnFailure()
    {
        var shipmentRepo = new FakeShipmentRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new CreateShipmentCommandHandler(shipmentRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new CreateShipmentCommand(Guid.NewGuid(), ValidAddress(), 0m), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Weight must be greater than zero.");
    }
}
