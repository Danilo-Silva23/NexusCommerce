using MediatR;
using Microsoft.Extensions.Logging;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ShoppingCart;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.ShoppingCart.Commands;

public sealed class ConvertCartToOrderCommandHandler(
    ICartRepository cartRepository,
    IProductRepository productRepository,
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher,
    IPromotionService promotionService,
    ILogger<ConvertCartToOrderCommandHandler> logger) : IRequestHandler<ConvertCartToOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ConvertCartToOrderCommand request, CancellationToken cancellationToken)
    {
        var cartIdResult = CartId.Create(request.CartId);
        if (cartIdResult.IsFailure)
            return Result.Failure<Guid>(cartIdResult.Error);

        var cart = await cartRepository.GetByIdAsync(cartIdResult.Value, cancellationToken);
        if (cart is null)
            return Result.Failure<Guid>("Cart not found.", ErrorType.NotFound);

        var convertResult = cart.MarkAsConverted();
        if (convertResult.IsFailure)
            return Result.Failure<Guid>(convertResult.Error);

        var productIds = cart.Items.Select(i => i.ProductId).ToList();
        var products = await productRepository.GetByIdsAsync(productIds, cancellationToken);

        var order = Order.Create(cart.CustomerId, request.ShippingAddress);

        foreach (var cartItem in cart.Items)
        {
            var product = products.FirstOrDefault(p => p.Id == cartItem.ProductId);

            if (product is null)
                return Result.Failure<Guid>($"Product {cartItem.ProductId.Value} is no longer available.", ErrorType.NotFound);

            if (!product.IsActive)
                return Result.Failure<Guid>($"Product {cartItem.ProductId.Value} is not available for purchase.");

            if (cartItem.Quantity.Value > product.Inventory.AvailableQuantity)
                return Result.Failure<Guid>($"Product {cartItem.ProductId.Value} has insufficient stock.");

            var addItemResult = order.AddItem(cartItem.ProductId, product.Name, product.Price, cartItem.Quantity);
            if (addItemResult.IsFailure)
                return Result.Failure<Guid>(addItemResult.Error);
        }

        var hasPromotionCode = !string.IsNullOrWhiteSpace(request.PromotionCode);
        var discountApplied = false;

        if (hasPromotionCode)
        {
            var discountResult = await promotionService.CalculateDiscountAsync(
                order.Total,
                request.PromotionCode!,
                cancellationToken);

            if (discountResult.IsSuccess)
            {
                var applyDiscountResult = order.ApplyDiscount(discountResult.Value);
                if (applyDiscountResult.IsFailure)
                    return Result.Failure<Guid>(applyDiscountResult.Error);

                discountApplied = true;
            }
            else
            {
                logger.LogDebug(
                    "Promotion code {Code} not applied to cart {CartId}: {Error}",
                    request.PromotionCode,
                    cart.Id,
                    discountResult.Error);
            }
        }

        await orderRepository.AddAsync(order, cancellationToken);

        var orderCommitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (orderCommitResult.IsFailure)
            return Result.Failure<Guid>(orderCommitResult.Error, orderCommitResult.ErrorType);

        await eventPublisher.PublishAsync(order.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(order.DomainEvents, cancellationToken);
        order.ClearDomainEvents();

        if (discountApplied)
        {
            var confirmUsageResult = await promotionService.ConfirmUsageAsync(request.PromotionCode!, cancellationToken);
            if (confirmUsageResult.IsFailure)
            {
                logger.LogError(
                    "Order {OrderId} was created with discount from promotion {Code}, but usage confirmation failed: {Error}. Manual reconciliation may be required.",
                    order.Id,
                    request.PromotionCode,
                    confirmUsageResult.Error);
            }
        }

        cartRepository.Update(cart);

        var cartCommitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (cartCommitResult.IsFailure)
        {
            logger.LogError(
                "Order {OrderId} was created successfully, but marking cart {CartId} as converted failed due to a concurrency conflict: {Error}.",
                order.Id,
                cart.Id,
                cartCommitResult.Error);
        }
        else
        {
            await eventPublisher.PublishAsync(cart.DomainEvents, cancellationToken);
            await domainEventDispatcher.DispatchAsync(cart.DomainEvents, cancellationToken);
            cart.ClearDomainEvents();
        }

        return Result.Success(order.Id.Value);
    }
}
