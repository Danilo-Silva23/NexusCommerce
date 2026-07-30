using MediatR;
using NexusCommerce.Application.Catalog.DTOs;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Catalog.Queries;

public sealed class GetProductByIdQueryHandler(IProductRepository productRepository)
    : IRequestHandler<GetProductByIdQuery, Result<ProductDto>>
{
    public async Task<Result<ProductDto>> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
    {
        var idResult = ProductId.Create(request.ProductId);
        if (idResult.IsFailure)
            return Result.Failure<ProductDto>(idResult.Error);

        var product = await productRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (product is null)
            return Result.Failure<ProductDto>("Product not found.", ErrorType.NotFound);

        return Result.Success(ProductMapper.ToDto(product));
    }
}
