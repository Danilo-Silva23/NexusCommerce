using FluentAssertions;
using NexusCommerce.Application.Shipping.Commands;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Application.Tests.Shipping;

public class DispatchShipmentCommandHandlerTests
{
    private static Address ValidAddress() =>
        Address.Create("Rua Augusta", "100", "Consolação", "São Paulo", "SP", "01305000").Value;

    [Fact]
    public async Task Handle_WhenPending_ShouldDispatch()
    {
        var shipmentRepo = new FakeShipmentRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var shipment = Shipment.Create(OrderId.New(), ValidAddress(), 2m).Value;
        shipmentRepo.Seed(shipment);

        var handler = new DispatchShipmentCommandHandler(shipmentRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new DispatchShipmentCommand(shipment.Id.Value, "Correios", "BR123"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        shipment.TrackingCode.Should().Be("BR123");
    }

    [Fact]
    public async Task Handle_WhenNotFound_ShouldReturnFailure()
    {
        var shipmentRepo = new FakeShipmentRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new DispatchShipmentCommandHandler(shipmentRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new DispatchShipmentCommand(Guid.NewGuid(), "Correios", "BR123"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Shipment not found.");
    }

    [Fact]
    public async Task Handle_WhenAlreadyDispatched_ShouldReturnFailure()
    {
        var shipmentRepo = new FakeShipmentRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var shipment = Shipment.Create(OrderId.New(), ValidAddress(), 2m).Value;
        shipment.Dispatch("Correios", "BR123");
        shipmentRepo.Seed(shipment);

        var handler = new DispatchShipmentCommandHandler(shipmentRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new DispatchShipmentCommand(shipment.Id.Value, "Sedex", "BR999"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
    }
}

public class MarkShipmentInTransitCommandHandlerTests
{
    private static Address ValidAddress() =>
        Address.Create("Rua Augusta", "100", "Consolação", "São Paulo", "SP", "01305000").Value;

    [Fact]
    public async Task Handle_WhenDispatched_ShouldMarkInTransit()
    {
        var shipmentRepo = new FakeShipmentRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var shipment = Shipment.Create(OrderId.New(), ValidAddress(), 2m).Value;
        shipment.Dispatch("Correios", "BR123");
        shipmentRepo.Seed(shipment);

        var handler = new MarkShipmentInTransitCommandHandler(shipmentRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new MarkShipmentInTransitCommand(shipment.Id.Value), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WhenPending_ShouldReturnFailure()
    {
        var shipmentRepo = new FakeShipmentRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var shipment = Shipment.Create(OrderId.New(), ValidAddress(), 2m).Value;
        shipmentRepo.Seed(shipment);

        var handler = new MarkShipmentInTransitCommandHandler(shipmentRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new MarkShipmentInTransitCommand(shipment.Id.Value), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
    }
}

public class MarkShipmentDeliveredCommandHandlerTests
{
    private static Address ValidAddress() =>
        Address.Create("Rua Augusta", "100", "Consolação", "São Paulo", "SP", "01305000").Value;

    [Fact]
    public async Task Handle_WhenInTransit_ShouldMarkDelivered()
    {
        var shipmentRepo = new FakeShipmentRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var shipment = Shipment.Create(OrderId.New(), ValidAddress(), 2m).Value;
        shipment.Dispatch("Correios", "BR123");
        shipment.MarkInTransit();
        shipmentRepo.Seed(shipment);

        var handler = new MarkShipmentDeliveredCommandHandler(shipmentRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new MarkShipmentDeliveredCommand(shipment.Id.Value), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WhenPending_ShouldReturnFailure()
    {
        var shipmentRepo = new FakeShipmentRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var shipment = Shipment.Create(OrderId.New(), ValidAddress(), 2m).Value;
        shipmentRepo.Seed(shipment);

        var handler = new MarkShipmentDeliveredCommandHandler(shipmentRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new MarkShipmentDeliveredCommand(shipment.Id.Value), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
    }
}

public class MarkShipmentFailedCommandHandlerTests
{
    private static Address ValidAddress() =>
        Address.Create("Rua Augusta", "100", "Consolação", "São Paulo", "SP", "01305000").Value;

    [Fact]
    public async Task Handle_WhenDispatched_ShouldMarkFailed()
    {
        var shipmentRepo = new FakeShipmentRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var shipment = Shipment.Create(OrderId.New(), ValidAddress(), 2m).Value;
        shipment.Dispatch("Correios", "BR123");
        shipmentRepo.Seed(shipment);

        var handler = new MarkShipmentFailedCommandHandler(shipmentRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new MarkShipmentFailedCommand(shipment.Id.Value, "Endereço não localizado"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WhenAlreadyDelivered_ShouldReturnFailure()
    {
        var shipmentRepo = new FakeShipmentRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var shipment = Shipment.Create(OrderId.New(), ValidAddress(), 2m).Value;
        shipment.Dispatch("Correios", "BR123");
        shipment.MarkInTransit();
        shipment.MarkAsDelivered();
        shipmentRepo.Seed(shipment);

        var handler = new MarkShipmentFailedCommandHandler(shipmentRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new MarkShipmentFailedCommand(shipment.Id.Value, "Tentativa tardia"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot fail a shipment that has already been delivered.");
    }
}
