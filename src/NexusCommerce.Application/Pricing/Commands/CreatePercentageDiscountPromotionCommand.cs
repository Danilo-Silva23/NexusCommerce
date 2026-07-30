using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Pricing.Commands;

public sealed record CreatePercentageDiscountPromotionCommand(
    string Code,
    decimal Percentage,
    DateTime ValidFrom,
    DateTime ValidUntil,
    decimal? MinimumOrderAmount,
    string? MinimumOrderCurrency,
    int? UsageLimit
) : IRequest<Result<Guid>>;
