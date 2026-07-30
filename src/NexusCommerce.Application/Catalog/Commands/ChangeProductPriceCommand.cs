using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Catalog.Commands;

public sealed record ChangeProductPriceCommand(Guid ProductId, decimal NewPrice, string Currency) : IRequest<Result>;
