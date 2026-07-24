using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Tests.Fakes;

internal sealed class FakeOrderRepository : IOrderRepository
{
    private readonly Dictionary<OrderId, Order> _orders = new();

    public Task<Order?> GetByIdAsync(OrderId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_orders.GetValueOrDefault(id));

    public Task<Order?> GetWithItemsAsync(OrderId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_orders.GetValueOrDefault(id));

    public Task<IReadOnlyList<Order>> GetByCustomerAsync(CustomerId customerId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Order>>(_orders.Values.Where(o => o.CustomerId == customerId).ToList());

    public Task AddAsync(Order aggregate, CancellationToken cancellationToken = default)
    {
        _orders[aggregate.Id] = aggregate;
        return Task.CompletedTask;
    }

    public void Update(Order aggregate) => _orders[aggregate.Id] = aggregate;

    public void Remove(Order aggregate) => _orders.Remove(aggregate.Id);
}
