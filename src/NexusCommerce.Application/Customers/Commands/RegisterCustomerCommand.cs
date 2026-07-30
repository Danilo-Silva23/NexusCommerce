using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Customers.Commands;

public sealed record RegisterCustomerCommand(string Name, string Email) : IRequest<Result<Guid>>;
