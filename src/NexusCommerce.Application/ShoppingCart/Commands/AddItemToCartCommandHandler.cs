using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ShoppingCart;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.ShoppingCart.Commands;

public sealed class AddItemToCartCommandHandler(
    ICartRepository cartRepository,
    IProductRepository productRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<AddItemToCartCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddItemToCartCommand request, CancellationToken cancellationToken)
    {
        var customerIdResult = CustomerId.Create(request.CustomerId);
        if (customerIdResult.IsFailure)
            return Result.Failure<Guid>(customerIdResult.Error);

        var productIdResult = ProductId.Create(request.ProductId);
        if (productIdResult.IsFailure)
            return Result.Failure<Guid>(productIdResult.Error);

        var quantityResult = Quantity.Create(request.Quantity);
        if (quantityResult.IsFailure)
            return Result.Failure<Guid>(quantityResult.Error);

        var product = await productRepository.GetByIdAsync(productIdResult.Value, cancellationToken);
        if (product is null)
            return Result.Failure<Guid>("Product not found.");

        if (!product.IsActive)
            return Result.Failure<Guid>("Product is not available for purchase.");

        // Estoque NÃO é validado aqui de propósito: o carrinho é estado
        // transitório/pré-checkout. A checagem definitiva acontece em
        // ConvertCartToOrderCommand.
        var cart = await cartRepository.GetActiveByCustomerAsync(customerIdResult.Value, cancellationToken);
        var isNewCart = cart is null;
        cart ??= Cart.Create(customerIdResult.Value);

        var addItemResult = cart.AddItem(productIdResult.Value, product.Name, product.Price, quantityResult.Value);
        if (addItemResult.IsFailure)
            return Result.Failure<Guid>(addItemResult.Error);

        if (isNewCart)
            await cartRepository.AddAsync(cart, cancellationToken);
        else
            cartRepository.Update(cart);

        await unitOfWork.CommitAsync(cancellationToken);
        await eventPublisher.PublishAsync(cart.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(cart.DomainEvents, cancellationToken);
        cart.ClearDomainEvents();

        return Result.Success(cart.Id.Value);
    }
}
