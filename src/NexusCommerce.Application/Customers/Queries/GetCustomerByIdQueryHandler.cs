using MediatR;
using NexusCommerce.Application.Customers.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Customers.Queries;

public sealed class GetCustomerByIdQueryHandler(ICustomerRepository customerRepository)
    : IRequestHandler<GetCustomerByIdQuery, Result<CustomerDto>>
{
    public async Task<Result<CustomerDto>> Handle(GetCustomerByIdQuery request, CancellationToken cancellationToken)
    {
        var idResult = CustomerId.Create(request.CustomerId);
        if (idResult.IsFailure)
            return Result.Failure<CustomerDto>(idResult.Error);

        var customer = await customerRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (customer is null)
            return Result.Failure<CustomerDto>("Customer not found.", ErrorType.NotFound);

        return Result.Success(CustomerMapper.ToDto(customer));
    }
}
