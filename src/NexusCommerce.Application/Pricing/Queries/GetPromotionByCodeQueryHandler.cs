using MediatR;
using NexusCommerce.Application.Pricing.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Pricing;

namespace NexusCommerce.Application.Pricing.Queries;

public sealed class GetPromotionByCodeQueryHandler(IPromotionRepository promotionRepository)
    : IRequestHandler<GetPromotionByCodeQuery, Result<PromotionDto>>
{
    public async Task<Result<PromotionDto>> Handle(GetPromotionByCodeQuery request, CancellationToken cancellationToken)
    {
        var promotion = await promotionRepository.GetByCodeAsync(request.Code, cancellationToken);
        if (promotion is null)
            return Result.Failure<PromotionDto>("Promotion not found.", ErrorType.NotFound);

        return Result.Success(PromotionMapper.ToDto(promotion));
    }
}
