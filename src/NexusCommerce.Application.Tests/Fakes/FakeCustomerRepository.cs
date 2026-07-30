using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Tests.Fakes;

internal sealed class FakeCustomerRepository : ICustomerRepository
{
    private readonly Dictionary<CustomerId, Customer> _customers = new();

    public void Seed(Customer customer) => _customers[customer.Id] = customer;

    public Task<Customer?> GetByIdAsync(CustomerId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_customers.GetValueOrDefault(id));

    public Task<Customer?> GetByEmailAsync(Email email, CancellationToken cancellationToken = default) =>
        Task.FromResult(_customers.Values.FirstOrDefault(c => c.Email == email));

    public Task<bool> ExistsAsync(CustomerId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_customers.ContainsKey(id));

    public Task AddAsync(Customer aggregate, CancellationToken cancellationToken = default)
    {
        _customers[aggregate.Id] = aggregate;
        return Task.CompletedTask;
    }

    public void Update(Customer aggregate) => _customers[aggregate.Id] = aggregate;

    public void Remove(Customer aggregate) => _customers.Remove(aggregate.Id);
}
