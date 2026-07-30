using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.ShoppingCart;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Repositories;

public sealed class EfCartRepository(AppDbContext dbContext) : ICartRepository
{
    public async Task<Cart?> GetByIdAsync(CartId id, CancellationToken cancellationToken = default) =>
        await dbContext.Carts.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<Cart?> GetActiveByCustomerAsync(CustomerId customerId, CancellationToken cancellationToken = default) =>
        await dbContext.Carts.FirstOrDefaultAsync(
            c => c.CustomerId == customerId && c.Status == CartStatus.Active,
            cancellationToken);

    public async Task<IReadOnlyList<Cart>> GetExpiredAsync(DateTime asOf, CancellationToken cancellationToken = default) =>
        await dbContext.Carts.Where(c => c.ExpiresAt <= asOf).ToListAsync(cancellationToken);

    public async Task AddAsync(Cart aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Carts.AddAsync(aggregate, cancellationToken);

    public void Update(Cart aggregate) => dbContext.Carts.Update(aggregate);

    public void Remove(Cart aggregate) => dbContext.Carts.Remove(aggregate);
}
