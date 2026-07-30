using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Tests.Fakes;

internal sealed class FakePromotionRepository : IPromotionRepository
{
    private readonly Dictionary<PromotionId, Promotion> _promotions = new();

    public void Seed(Promotion promotion) => _promotions[promotion.Id] = promotion;

    public Task<Promotion?> GetByIdAsync(PromotionId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_promotions.GetValueOrDefault(id));

    public Task<Promotion?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        Task.FromResult(_promotions.Values.FirstOrDefault(
            p => string.Equals(p.Code, code.Trim(), StringComparison.OrdinalIgnoreCase)));

    public Task AddAsync(Promotion aggregate, CancellationToken cancellationToken = default)
    {
        _promotions[aggregate.Id] = aggregate;
        return Task.CompletedTask;
    }

    public void Update(Promotion aggregate) => _promotions[aggregate.Id] = aggregate;

    public void Remove(Promotion aggregate) => _promotions.Remove(aggregate.Id);
}
