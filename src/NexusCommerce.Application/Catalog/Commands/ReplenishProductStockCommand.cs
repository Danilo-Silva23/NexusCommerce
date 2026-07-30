using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Catalog.Commands;

public sealed record ReplenishProductStockCommand(Guid ProductId, int Amount) : IRequest<Result>;
