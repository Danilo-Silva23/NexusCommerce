using FluentAssertions;
using NexusCommerce.Application.Catalog.Commands;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Application.Tests.Catalog;

public class ReplenishProductStockCommandHandlerTests
{
    [Fact]
    public async Task Handle_WithValidAmount_ShouldIncreaseStockAndPublishEvent()
    {
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var product = Product.Create("Mouse Gamer", MoneyFactory.Create(150m).Value, 10).Value;
        productRepo.Seed(product);

        var handler = new ReplenishProductStockCommandHandler(productRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ReplenishProductStockCommand(product.Id.Value, 5), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        product.Inventory.QuantityOnHand.Should().Be(15);
        eventPublisher.PublishedEvents.Should().Contain(e => e is ProductStockReplenishedEvent);
    }

    [Fact]
    public async Task Handle_WhenProductNotFound_ShouldReturnFailure()
    {
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new ReplenishProductStockCommandHandler(productRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ReplenishProductStockCommand(Guid.NewGuid(), 5), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Product not found.");
    }

    [Fact]
    public async Task Handle_WithNonPositiveAmount_ShouldReturnFailure()
    {
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var product = Product.Create("Mouse Gamer", MoneyFactory.Create(150m).Value, 10).Value;
        productRepo.Seed(product);

        var handler = new ReplenishProductStockCommandHandler(productRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ReplenishProductStockCommand(product.Id.Value, 0), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Replenish amount must be greater than zero.");
    }
}
