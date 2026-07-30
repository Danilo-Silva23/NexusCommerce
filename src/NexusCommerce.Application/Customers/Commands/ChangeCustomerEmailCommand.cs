using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Customers.Commands;

public sealed record ChangeCustomerEmailCommand(Guid CustomerId, string NewEmail) : IRequest<Result>;
