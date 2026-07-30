using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Catalog.Commands;

public sealed record DeactivateProductCommand(Guid ProductId) : IRequest<Result>;
