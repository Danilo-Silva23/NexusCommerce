using MediatR;
using NexusCommerce.Application.Customers.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Customers.Queries;

public sealed class GetCustomerByEmailQueryHandler(ICustomerRepository customerRepository)
    : IRequestHandler<GetCustomerByEmailQuery, Result<CustomerDto>>
{
    public async Task<Result<CustomerDto>> Handle(GetCustomerByEmailQuery request, CancellationToken cancellationToken)
    {
        var emailResult = Email.Create(request.Email);
        if (emailResult.IsFailure)
            return Result.Failure<CustomerDto>(emailResult.Error);

        var customer = await customerRepository.GetByEmailAsync(emailResult.Value, cancellationToken);
        if (customer is null)
            return Result.Failure<CustomerDto>("Customer not found.", ErrorType.NotFound);

        return Result.Success(CustomerMapper.ToDto(customer));
    }
}
