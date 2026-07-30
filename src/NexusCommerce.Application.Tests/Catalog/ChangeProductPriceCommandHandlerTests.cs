using FluentAssertions;
using NexusCommerce.Application.Catalog.Commands;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Application.Tests.Catalog;

public class ChangeProductPriceCommandHandlerTests
{
    [Fact]
    public async Task Handle_WhenProductActive_ShouldChangePrice()
    {
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var product = Product.Create("Mouse Gamer", MoneyFactory.Create(150m).Value, 10).Value;
        productRepo.Seed(product);

        var handler = new ChangeProductPriceCommandHandler(productRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ChangeProductPriceCommand(product.Id.Value, 180m, "BRL"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        product.Price.Amount.Should().Be(180m);
    }

    [Fact]
    public async Task Handle_WhenProductNotFound_ShouldReturnFailure()
    {
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new ChangeProductPriceCommandHandler(productRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ChangeProductPriceCommand(Guid.NewGuid(), 180m, "BRL"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Product not found.");
    }

    [Fact]
    public async Task Handle_WhenProductInactive_ShouldReturnFailure()
    {
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var product = Product.Create("Mouse Gamer", MoneyFactory.Create(150m).Value, 10).Value;
        product.Deactivate();
        productRepo.Seed(product);

        var handler = new ChangeProductPriceCommandHandler(productRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ChangeProductPriceCommand(product.Id.Value, 180m, "BRL"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot change price of an inactive product.");
    }

    [Fact]
    public async Task Handle_WithInvalidNewPrice_ShouldReturnFailure()
    {
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var product = Product.Create("Mouse Gamer", MoneyFactory.Create(150m).Value, 10).Value;
        productRepo.Seed(product);

        var handler = new ChangeProductPriceCommandHandler(productRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ChangeProductPriceCommand(product.Id.Value, -5m, "BRL"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
    }
}
