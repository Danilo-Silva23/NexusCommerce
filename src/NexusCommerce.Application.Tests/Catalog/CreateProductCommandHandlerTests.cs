using FluentAssertions;
using NexusCommerce.Application.Catalog.Commands;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Events;
using Xunit;

namespace NexusCommerce.Application.Tests.Catalog;

public class CreateProductCommandHandlerTests
{
    [Fact]
    public async Task Handle_WithValidData_ShouldCreateProductAndPublishEvent()
    {
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new CreateProductCommandHandler(productRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new CreateProductCommand("Mouse Gamer", 150m, "BRL", 10), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        unitOfWork.CommitCount.Should().Be(1);
        eventPublisher.PublishedEvents.Should().Contain(e => e is ProductRegisteredEvent);
        dispatcher.DispatchedEvents.Should().Contain(e => e is ProductRegisteredEvent);
    }

    [Fact]
    public async Task Handle_WithInvalidName_ShouldReturnFailure()
    {
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new CreateProductCommandHandler(productRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new CreateProductCommand("A", 150m, "BRL", 10), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        unitOfWork.CommitCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WithNegativePrice_ShouldReturnFailure()
    {
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new CreateProductCommandHandler(productRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new CreateProductCommand("Mouse Gamer", -1m, "BRL", 10), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Money amount cannot be negative.");
    }

    [Fact]
    public async Task Handle_WithNegativeInitialStock_ShouldReturnFailure()
    {
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new CreateProductCommandHandler(productRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new CreateProductCommand("Mouse Gamer", 150m, "BRL", -1), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Initial stock quantity cannot be negative.");
    }
}
