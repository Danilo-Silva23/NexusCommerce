using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ShoppingCart;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.ShoppingCart.Commands;

public sealed class ClearCartCommandHandler(
    ICartRepository cartRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<ClearCartCommand, Result>
{
    public async Task<Result> Handle(ClearCartCommand request, CancellationToken cancellationToken)
    {
        var cartIdResult = CartId.Create(request.CartId);
        if (cartIdResult.IsFailure)
            return Result.Failure(cartIdResult.Error);

        var cart = await cartRepository.GetByIdAsync(cartIdResult.Value, cancellationToken);
        if (cart is null)
            return Result.Failure("Cart not found.", ErrorType.NotFound);

        var clearResult = cart.Clear();
        if (clearResult.IsFailure)
            return clearResult;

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
