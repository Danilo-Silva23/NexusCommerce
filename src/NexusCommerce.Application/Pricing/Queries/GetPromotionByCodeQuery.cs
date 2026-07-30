using MediatR;
using NexusCommerce.Application.Pricing.DTOs;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Pricing.Queries;

public sealed record GetPromotionByCodeQuery(string Code) : IRequest<Result<PromotionDto>>;
