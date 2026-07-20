using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Customers;

public interface ICustomerRepository : IRepository<Customer, CustomerId>
{
    Task<Customer?> GetByEmailAsync(Email email, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(CustomerId id, CancellationToken cancellationToken = default);
}
