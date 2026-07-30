using MediatR;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Pricing.Commands;

public sealed record CreateFixedAmountDiscountPromotionCommand(
    string Code,
    decimal FixedAmount,
    string Currency,
    DateTime ValidFrom,
    DateTime ValidUntil,
    decimal? MinimumOrderAmount,
    int? UsageLimit
) : IRequest<Result<Guid>>;
