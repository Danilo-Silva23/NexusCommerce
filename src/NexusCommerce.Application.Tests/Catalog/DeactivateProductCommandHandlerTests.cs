using FluentAssertions;
using NexusCommerce.Application.Catalog.Commands;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Application.Tests.Catalog;

public class DeactivateProductCommandHandlerTests
{
    [Fact]
    public async Task Handle_WhenActive_ShouldDeactivate()
    {
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var product = Product.Create("Mouse Gamer", MoneyFactory.Create(150m).Value, 10).Value;
        productRepo.Seed(product);

        var handler = new DeactivateProductCommandHandler(productRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new DeactivateProductCommand(product.Id.Value), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        product.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_WhenAlreadyInactive_ShouldReturnFailure()
    {
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var product = Product.Create("Mouse Gamer", MoneyFactory.Create(150m).Value, 10).Value;
        product.Deactivate();
        productRepo.Seed(product);

        var handler = new DeactivateProductCommandHandler(productRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new DeactivateProductCommand(product.Id.Value), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Product is already inactive.");
    }

    [Fact]
    public async Task Handle_WhenProductNotFound_ShouldReturnFailure()
    {
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new DeactivateProductCommandHandler(productRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new DeactivateProductCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Product not found.");
    }
}
