using MediatR;
using NexusCommerce.Application.Catalog.DTOs;
using NexusCommerce.Domain.Catalog;

namespace NexusCommerce.Application.Catalog.Queries;

public sealed class GetActiveProductsQueryHandler(IProductRepository productRepository)
    : IRequestHandler<GetActiveProductsQuery, IReadOnlyList<ProductDto>>
{
    public async Task<IReadOnlyList<ProductDto>> Handle(GetActiveProductsQuery request, CancellationToken cancellationToken)
    {
        var products = await productRepository.GetActiveAsync(cancellationToken);
        return products.Select(ProductMapper.ToDto).ToList();
    }
}
