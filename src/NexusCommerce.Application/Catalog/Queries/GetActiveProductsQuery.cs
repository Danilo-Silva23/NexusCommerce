using MediatR;
using NexusCommerce.Application.Catalog.DTOs;

namespace NexusCommerce.Application.Catalog.Queries;

public sealed record GetActiveProductsQuery : IRequest<IReadOnlyList<ProductDto>>;
