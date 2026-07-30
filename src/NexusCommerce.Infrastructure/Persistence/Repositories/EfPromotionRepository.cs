using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Repositories;

public sealed class EfPromotionRepository(AppDbContext dbContext) : IPromotionRepository
{
    public async Task<Promotion?> GetByIdAsync(PromotionId id, CancellationToken cancellationToken = default) =>
        await dbContext.Promotions.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<Promotion?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var normalizedCode = code.Trim().ToUpperInvariant();
        return await dbContext.Promotions.FirstOrDefaultAsync(p => p.Code == normalizedCode, cancellationToken);
    }

    public async Task AddAsync(Promotion aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Promotions.AddAsync(aggregate, cancellationToken);

    public void Update(Promotion aggregate) => dbContext.Promotions.Update(aggregate);

    public void Remove(Promotion aggregate) => dbContext.Promotions.Remove(aggregate);
}
