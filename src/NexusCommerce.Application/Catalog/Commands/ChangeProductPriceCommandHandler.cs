using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Catalog.Commands;

public sealed class ChangeProductPriceCommandHandler(
    IProductRepository productRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<ChangeProductPriceCommand, Result>
{
    public async Task<Result> Handle(ChangeProductPriceCommand request, CancellationToken cancellationToken)
    {
        var idResult = ProductId.Create(request.ProductId);
        if (idResult.IsFailure)
            return Result.Failure(idResult.Error);

        var product = await productRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (product is null)
            return Result.Failure("Product not found.", ErrorType.NotFound);

        var priceResult = MoneyFactory.Create(request.NewPrice, request.Currency);
        if (priceResult.IsFailure)
            return Result.Failure(priceResult.Error);

        var changeResult = product.ChangePrice(priceResult.Value);
        if (changeResult.IsFailure)
            return changeResult;

        productRepository.Update(product);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(product.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(product.DomainEvents, cancellationToken);
        product.ClearDomainEvents();

        return Result.Success();
    }
}
