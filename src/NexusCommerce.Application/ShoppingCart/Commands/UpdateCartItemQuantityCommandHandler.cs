using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ShoppingCart;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.ShoppingCart.Commands;

public sealed class UpdateCartItemQuantityCommandHandler(
    ICartRepository cartRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<UpdateCartItemQuantityCommand, Result>
{
    public async Task<Result> Handle(UpdateCartItemQuantityCommand request, CancellationToken cancellationToken)
    {
        var cartIdResult = CartId.Create(request.CartId);
        if (cartIdResult.IsFailure)
            return Result.Failure(cartIdResult.Error);

        var productIdResult = ProductId.Create(request.ProductId);
        if (productIdResult.IsFailure)
            return Result.Failure(productIdResult.Error);

        var quantityResult = Quantity.Create(request.Quantity);
        if (quantityResult.IsFailure)
            return Result.Failure(quantityResult.Error);

        var cart = await cartRepository.GetByIdAsync(cartIdResult.Value, cancellationToken);
        if (cart is null)
            return Result.Failure("Cart not found.", ErrorType.NotFound);

        var updateResult = cart.UpdateItemQuantity(productIdResult.Value, quantityResult.Value);
        if (updateResult.IsFailure)
            return updateResult;

        cartRepository.Update(cart);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(cart.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(cart.DomainEvents, cancellationToken);
        cart.ClearDomainEvents();

        return Result.Success();
    }
}
