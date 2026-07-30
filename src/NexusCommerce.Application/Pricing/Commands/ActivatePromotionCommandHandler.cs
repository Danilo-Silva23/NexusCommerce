using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Pricing.Commands;

public sealed class ActivatePromotionCommandHandler(
    IPromotionRepository promotionRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<ActivatePromotionCommand, Result>
{
    public async Task<Result> Handle(ActivatePromotionCommand request, CancellationToken cancellationToken)
    {
        var idResult = PromotionId.Create(request.PromotionId);
        if (idResult.IsFailure)
            return Result.Failure(idResult.Error);

        var promotion = await promotionRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (promotion is null)
            return Result.Failure("Promotion not found.", ErrorType.NotFound);

        var activateResult = promotion.Activate();
        if (activateResult.IsFailure)
            return activateResult;

        promotionRepository.Update(promotion);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(promotion.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(promotion.DomainEvents, cancellationToken);
        promotion.ClearDomainEvents();

        return Result.Success();
    }
}
