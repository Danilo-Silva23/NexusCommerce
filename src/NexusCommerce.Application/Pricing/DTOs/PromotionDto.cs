using NexusCommerce.Domain.Pricing;

namespace NexusCommerce.Application.Pricing.DTOs;

public sealed record PromotionDto(
    Guid Id,
    string Code,
    string Type,
    decimal? PercentageValue,
    decimal? FixedAmountValue,
    string? Currency,
    DateTime ValidFrom,
    DateTime ValidUntil,
    int? UsageLimit,
    int UsageCount,
    bool IsActive
);

internal static class PromotionMapper
{
    public static PromotionDto ToDto(Promotion promotion) => new(
        promotion.Id.Value,
        promotion.Code,
        promotion.Type.ToString(),
        promotion.PercentageValue?.Value,
        promotion.FixedAmountValue?.Amount,
        promotion.FixedAmountValue?.Currency,
        promotion.ValidFrom,
        promotion.ValidUntil,
        promotion.UsageLimit,
        promotion.UsageCount,
        promotion.IsActive);
}
