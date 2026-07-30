using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Repositories;

/// <summary>
/// GetByIdAsync e GetWithItemsAsync fazem a MESMA query: Items é owned type
/// (OwnsMany), sempre carregado junto com o Order pelo EF Core — não existe
/// "Order sem Items" nesta modelagem. A distinção na interface do Domain
/// antecipava uma estratégia de lazy loading que não está em uso.
/// </summary>
public sealed class EfOrderRepository(AppDbContext dbContext) : IOrderRepository
{
    public async Task<Order?> GetByIdAsync(OrderId id, CancellationToken cancellationToken = default) =>
        await dbContext.Orders.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public async Task<Order?> GetWithItemsAsync(OrderId id, CancellationToken cancellationToken = default) =>
        await dbContext.Orders.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Order>> GetByCustomerAsync(CustomerId customerId, CancellationToken cancellationToken = default) =>
        await dbContext.Orders.Where(o => o.CustomerId == customerId).ToListAsync(cancellationToken);

    public async Task AddAsync(Order aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Orders.AddAsync(aggregate, cancellationToken);

    public void Update(Order aggregate) => dbContext.Orders.Update(aggregate);

    public void Remove(Order aggregate) => dbContext.Orders.Remove(aggregate);
}
