using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Pricing.Commands;

public sealed class CreatePercentageDiscountPromotionCommandHandler(
    IPromotionRepository promotionRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<CreatePercentageDiscountPromotionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePercentageDiscountPromotionCommand request, CancellationToken cancellationToken)
    {
        var percentageResult = Percentage.Create(request.Percentage);
        if (percentageResult.IsFailure)
            return Result.Failure<Guid>(percentageResult.Error);

        Money? minimumOrderAmount = null;
        if (request.MinimumOrderAmount.HasValue)
        {
            var minimumAmountResult = MoneyFactory.Create(
                request.MinimumOrderAmount.Value,
                request.MinimumOrderCurrency ?? MoneyFactory.DefaultCurrency);

            if (minimumAmountResult.IsFailure)
                return Result.Failure<Guid>(minimumAmountResult.Error);

            minimumOrderAmount = minimumAmountResult.Value;
        }

        var existingPromotion = await promotionRepository.GetByCodeAsync(request.Code, cancellationToken);
        if (existingPromotion is not null)
            return Result.Failure<Guid>($"Promotion code '{request.Code}' already exists.", ErrorType.Conflict);

        var promotionResult = Promotion.CreatePercentageDiscount(
            request.Code,
            percentageResult.Value,
            request.ValidFrom,
            request.ValidUntil,
            minimumOrderAmount,
            request.UsageLimit);

        if (promotionResult.IsFailure)
            return Result.Failure<Guid>(promotionResult.Error);

        var promotion = promotionResult.Value;

        await promotionRepository.AddAsync(promotion, cancellationToken);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return Result.Failure<Guid>(commitResult.Error, commitResult.ErrorType);

        await eventPublisher.PublishAsync(promotion.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(promotion.DomainEvents, cancellationToken);
        promotion.ClearDomainEvents();

        return Result.Success(promotion.Id.Value);
    }
}
