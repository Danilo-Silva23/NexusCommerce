using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Repositories;

public sealed class EfProductRepository(AppDbContext dbContext) : IProductRepository
{
    public async Task<Product?> GetByIdAsync(ProductId id, CancellationToken cancellationToken = default) =>
        await dbContext.Products.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Product>> GetByIdsAsync(IEnumerable<ProductId> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();
        return await dbContext.Products.Where(p => idList.Contains(p.Id)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Product>> GetActiveAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Products.Where(p => p.IsActive).ToListAsync(cancellationToken);

    public async Task AddAsync(Product aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Products.AddAsync(aggregate, cancellationToken);

    public void Update(Product aggregate) => dbContext.Products.Update(aggregate);

    public void Remove(Product aggregate) => dbContext.Products.Remove(aggregate);
}
