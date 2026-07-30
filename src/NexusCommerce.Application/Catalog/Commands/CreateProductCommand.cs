using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Catalog.Commands;

public sealed record CreateProductCommand(string Name, decimal Price, string Currency, int InitialStock) : IRequest<Result<Guid>>;
