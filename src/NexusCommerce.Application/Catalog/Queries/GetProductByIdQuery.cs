using MediatR;
using NexusCommerce.Application.Catalog.DTOs;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Catalog.Queries;

public sealed record GetProductByIdQuery(Guid ProductId) : IRequest<Result<ProductDto>>;
