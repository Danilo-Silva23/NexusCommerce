using FluentAssertions;
using NexusCommerce.Application.Catalog.Queries;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Application.Tests.Catalog;

public class GetProductByIdQueryHandlerTests
{
    [Fact]
    public async Task Handle_WhenExists_ShouldReturnDto()
    {
        var productRepo = new FakeProductRepository();
        var product = Product.Create("Mouse Gamer", MoneyFactory.Create(150m).Value, 10).Value;
        productRepo.Seed(product);

        var handler = new GetProductByIdQueryHandler(productRepo);
        var result = await handler.Handle(new GetProductByIdQuery(product.Id.Value), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be("Mouse Gamer");
        result.Value.AvailableQuantity.Should().Be(10);
    }

    [Fact]
    public async Task Handle_WhenNotFound_ShouldReturnFailure()
    {
        var productRepo = new FakeProductRepository();

        var handler = new GetProductByIdQueryHandler(productRepo);
        var result = await handler.Handle(new GetProductByIdQuery(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Product not found.");
    }
}

public class GetActiveProductsQueryHandlerTests
{
    [Fact]
    public async Task Handle_ShouldReturnOnlyActiveProducts()
    {
        var productRepo = new FakeProductRepository();
        var activeProduct = Product.Create("Ativo", MoneyFactory.Create(100m).Value, 5).Value;
        var inactiveProduct = Product.Create("Inativo", MoneyFactory.Create(50m).Value, 5).Value;
        inactiveProduct.Deactivate();
        productRepo.Seed(activeProduct);
        productRepo.Seed(inactiveProduct);

        var handler = new GetActiveProductsQueryHandler(productRepo);
        var result = await handler.Handle(new GetActiveProductsQuery(), CancellationToken.None);

        result.Should().ContainSingle(p => p.Name == "Ativo");
    }
}
