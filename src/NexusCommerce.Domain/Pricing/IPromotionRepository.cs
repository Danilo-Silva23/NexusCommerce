using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Pricing;

public interface IPromotionRepository : IRepository<Promotion, PromotionId>
{
    Task<Promotion?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);
}
