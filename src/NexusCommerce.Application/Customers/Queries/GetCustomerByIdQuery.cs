using MediatR;
using NexusCommerce.Application.Customers.DTOs;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Customers.Queries;

public sealed record GetCustomerByIdQuery(Guid CustomerId) : IRequest<Result<CustomerDto>>;
