using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Pricing.Commands;

public sealed class CreateFixedAmountDiscountPromotionCommandHandler(
    IPromotionRepository promotionRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<CreateFixedAmountDiscountPromotionCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateFixedAmountDiscountPromotionCommand request, CancellationToken cancellationToken)
    {
        var fixedAmountResult = MoneyFactory.Create(request.FixedAmount, request.Currency);
        if (fixedAmountResult.IsFailure)
            return Result.Failure<Guid>(fixedAmountResult.Error);

        Money? minimumOrderAmount = null;
        if (request.MinimumOrderAmount.HasValue)
        {
            var minimumAmountResult = MoneyFactory.Create(request.MinimumOrderAmount.Value, request.Currency);
            if (minimumAmountResult.IsFailure)
                return Result.Failure<Guid>(minimumAmountResult.Error);

            minimumOrderAmount = minimumAmountResult.Value;
        }

        var existingPromotion = await promotionRepository.GetByCodeAsync(request.Code, cancellationToken);
        if (existingPromotion is not null)
            return Result.Failure<Guid>($"Promotion code '{request.Code}' already exists.", ErrorType.Conflict);

        var promotionResult = Promotion.CreateFixedAmountDiscount(
            request.Code,
            fixedAmountResult.Value,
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
