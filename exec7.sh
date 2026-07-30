#!/bin/bash
set -e

DOMAIN_PROJ=$(find . -iname "NexusCommerce.Domain.csproj" | head -n 1)
APP_PROJ=$(find . -iname "NexusCommerce.Application.csproj" | head -n 1)
API_PROJ=$(find . -iname "NexusCommerce.Api.csproj" | head -n 1)

if [ -z "$DOMAIN_PROJ" ] || [ -z "$APP_PROJ" ] || [ -z "$API_PROJ" ]; then
  echo "Domain, Application ou Api não encontrados. Rode a partir da raiz da solution."
  exit 1
fi

DOMAIN_DIR=$(dirname "$DOMAIN_PROJ")
APP_DIR=$(dirname "$APP_PROJ")
API_DIR=$(dirname "$API_PROJ")

# =========================================================
# 1) Domain/Common — Result ganha ErrorType (aditivo, com
#    default = Validation, então NADA que já existe quebra).
# =========================================================

cat > "$DOMAIN_DIR/Common/Result.cs" << 'EOF'
namespace NexusCommerce.Domain.Common;

/// <summary>
/// Categoria do erro — existe só pra permitir que a API mapeie Result.Failure
/// pro código HTTP certo (404/409/400) sem recorrer a parsing de string.
/// Default é Validation em toda a API pública, então nenhum Result.Failure(...)
/// já escrito no projeto precisa mudar — só os que representam "não encontrado"
/// ou "conflito" passam a informar isso explicitamente.
/// </summary>
public enum ErrorType
{
    /// <summary>Regra de negócio violada ou input inválido. Mapeia para 400.</summary>
    Validation = 0,

    /// <summary>Recurso referenciado não existe. Mapeia para 404.</summary>
    NotFound = 1,

    /// <summary>Estado atual conflita com a operação (duplicado, corrida de concorrência). Mapeia para 409.</summary>
    Conflict = 2
}

public class Result
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public string Error { get; }
    public ErrorType ErrorType { get; }

    protected internal Result(bool isSuccess, string error, ErrorType errorType = ErrorType.Validation)
    {
        if (isSuccess && !string.IsNullOrEmpty(error))
            throw new InvalidOperationException("A successful result cannot have an error message.");

        if (!isSuccess && string.IsNullOrEmpty(error))
            throw new InvalidOperationException("A failed result must have an error message.");

        IsSuccess = isSuccess;
        Error = error;
        ErrorType = errorType;
    }

    public static Result Success() => new(true, string.Empty);

    public static Result Failure(string error, ErrorType errorType = ErrorType.Validation) => new(false, error, errorType);

    public static Result<T> Success<T>(T value) => new(value, true, string.Empty);

    public static Result<T> Failure<T>(string error, ErrorType errorType = ErrorType.Validation) => new(default!, false, error, errorType);
}

public sealed class Result<T> : Result
{
    private readonly T _value;

    public T Value => IsSuccess
        ? _value
        : throw new InvalidOperationException("Cannot access the value of a failed result.");

    internal Result(T value, bool isSuccess, string error, ErrorType errorType = ErrorType.Validation)
        : base(isSuccess, error, errorType)
    {
        _value = value;
    }
}
EOF

# =========================================================
# 2) UnitOfWorkExtensions — conflito de concorrência agora
#    é ErrorType.Conflict (409), não Validation (400).
# =========================================================

cat > "$APP_DIR/Common/UnitOfWorkExtensions.cs" << 'EOF'
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Common;

public static class UnitOfWorkExtensions
{
    private const string ConcurrencyConflictMessage =
        "The record was modified by another operation before this change could be saved. Please retry the request.";

    public static async Task<Result> CommitOrConflictAsync(this IUnitOfWork unitOfWork, CancellationToken cancellationToken = default)
    {
        var committed = await unitOfWork.CommitAsync(cancellationToken);
        return committed ? Result.Success() : Result.Failure(ConcurrencyConflictMessage, ErrorType.Conflict);
    }
}
EOF

# =========================================================
# 3) API — ResultHttpExtensions mapeia por ErrorType agora
# =========================================================

cat > "$API_DIR/Common/ResultHttpExtensions.cs" << 'EOF'
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Api.Common;

public sealed record ErrorResponse(string Error);

public static class ResultHttpExtensions
{
    public static IResult ToHttpResult(this Result result)
    {
        if (result.IsSuccess)
            return Results.NoContent();

        return result.ErrorType switch
        {
            ErrorType.NotFound => Results.NotFound(new ErrorResponse(result.Error)),
            ErrorType.Conflict => Results.Conflict(new ErrorResponse(result.Error)),
            _ => Results.BadRequest(new ErrorResponse(result.Error))
        };
    }

    public static IResult ToHttpResult<T>(this Result<T> result)
    {
        if (result.IsSuccess)
            return Results.Ok(result.Value);

        return result.ErrorType switch
        {
            ErrorType.NotFound => Results.NotFound(new ErrorResponse(result.Error)),
            ErrorType.Conflict => Results.Conflict(new ErrorResponse(result.Error)),
            _ => Results.BadRequest(new ErrorResponse(result.Error))
        };
    }
}
EOF

# =========================================================
# 4) Handlers — cada "not found" vira ErrorType.NotFound,
#    cada "já existe / duplicado / em progresso" vira
#    ErrorType.Conflict. Resto do arquivo idêntico ao que
#    já estava (mesma lógica da correção do Débito #3).
# =========================================================

cat > "$APP_DIR/Sales/Commands/CreateOrderCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Sales.Commands;

public sealed class CreateOrderCommandHandler(
    IOrderRepository orderRepository,
    ICustomerRepository customerRepository,
    IProductRepository productRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<CreateOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        var customerIdResult = CustomerId.Create(request.CustomerId);
        if (customerIdResult.IsFailure)
            return Result.Failure<Guid>(customerIdResult.Error);

        var customerExists = await customerRepository.ExistsAsync(customerIdResult.Value, cancellationToken);
        if (!customerExists)
            return Result.Failure<Guid>("Customer not found.", ErrorType.NotFound);

        if (request.Items.Count == 0)
            return Result.Failure<Guid>("Order must contain at least one item.");

        var productIdResults = request.Items
            .Select(item => ProductId.Create(item.ProductId))
            .ToList();

        var invalidProductId = productIdResults.FirstOrDefault(r => r.IsFailure);
        if (invalidProductId is not null)
            return Result.Failure<Guid>(invalidProductId.Error);

        var productIds = productIdResults.Select(r => r.Value).ToList();
        var products = await productRepository.GetByIdsAsync(productIds, cancellationToken);

        var order = Order.Create(customerIdResult.Value, request.ShippingAddress);

        foreach (var itemRequest in request.Items)
        {
            var productId = ProductId.Create(itemRequest.ProductId).Value;
            var product = products.FirstOrDefault(p => p.Id == productId);

            if (product is null)
                return Result.Failure<Guid>($"Product {itemRequest.ProductId} not found.", ErrorType.NotFound);

            if (!product.IsActive)
                return Result.Failure<Guid>($"Product {itemRequest.ProductId} is not available for purchase.");

            var quantityResult = Quantity.Create(itemRequest.Quantity);
            if (quantityResult.IsFailure)
                return Result.Failure<Guid>(quantityResult.Error);

            if (quantityResult.Value.Value > product.Inventory.AvailableQuantity)
                return Result.Failure<Guid>($"Product {itemRequest.ProductId} has insufficient stock.");

            var addItemResult = order.AddItem(productId, product.Name, product.Price, quantityResult.Value);
            if (addItemResult.IsFailure)
                return Result.Failure<Guid>(addItemResult.Error);
        }

        await orderRepository.AddAsync(order, cancellationToken);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return Result.Failure<Guid>(commitResult.Error, commitResult.ErrorType);

        await eventPublisher.PublishAsync(order.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(order.DomainEvents, cancellationToken);
        order.ClearDomainEvents();

        return Result.Success(order.Id.Value);
    }
}
EOF

cat > "$APP_DIR/Sales/Commands/ConfirmOrderCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Sales.Commands;

public sealed class ConfirmOrderCommandHandler(
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<ConfirmOrderCommand, Result>
{
    public async Task<Result> Handle(ConfirmOrderCommand request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure(orderIdResult.Error);

        var order = await orderRepository.GetWithItemsAsync(orderIdResult.Value, cancellationToken);
        if (order is null)
            return Result.Failure("Order not found.", ErrorType.NotFound);

        var confirmResult = order.Confirm();
        if (confirmResult.IsFailure)
            return confirmResult;

        orderRepository.Update(order);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(order.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(order.DomainEvents, cancellationToken);
        order.ClearDomainEvents();

        return Result.Success();
    }
}
EOF

cat > "$APP_DIR/Sales/Commands/CancelOrderCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Sales.Commands;

public sealed class CancelOrderCommandHandler(
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<CancelOrderCommand, Result>
{
    public async Task<Result> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure(orderIdResult.Error);

        var order = await orderRepository.GetWithItemsAsync(orderIdResult.Value, cancellationToken);
        if (order is null)
            return Result.Failure("Order not found.", ErrorType.NotFound);

        var cancelResult = order.Cancel(request.Reason);
        if (cancelResult.IsFailure)
            return cancelResult;

        orderRepository.Update(order);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(order.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(order.DomainEvents, cancellationToken);
        order.ClearDomainEvents();

        return Result.Success();
    }
}
EOF

cat > "$APP_DIR/Sales/Queries/GetOrderByIdQueryHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Sales.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Sales.Queries;

public sealed class GetOrderByIdQueryHandler(IOrderRepository orderRepository)
    : IRequestHandler<GetOrderByIdQuery, Result<OrderDto>>
{
    public async Task<Result<OrderDto>> Handle(GetOrderByIdQuery request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure<OrderDto>(orderIdResult.Error);

        var order = await orderRepository.GetWithItemsAsync(orderIdResult.Value, cancellationToken);
        if (order is null)
            return Result.Failure<OrderDto>("Order not found.", ErrorType.NotFound);

        var itemDtos = order.Items
            .Select(item => new OrderItemDto(
                item.ProductId.Value,
                item.ProductName,
                item.UnitPrice.Amount,
                item.UnitPrice.Currency,
                item.Quantity.Value,
                item.Subtotal.Amount))
            .ToList();

        var dto = new OrderDto(
            order.Id.Value,
            order.CustomerId.Value,
            order.Status.ToString(),
            order.Total.Amount,
            order.Total.Currency,
            order.CreatedAt,
            order.ConfirmedAt,
            itemDtos);

        return Result.Success(dto);
    }
}
EOF

cat > "$APP_DIR/ShoppingCart/Commands/AddItemToCartCommandHandler.cs" << 'EOF'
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
            return Result.Failure<Guid>("Product not found.", ErrorType.NotFound);

        if (!product.IsActive)
            return Result.Failure<Guid>("Product is not available for purchase.");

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

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return Result.Failure<Guid>(commitResult.Error, commitResult.ErrorType);

        await eventPublisher.PublishAsync(cart.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(cart.DomainEvents, cancellationToken);
        cart.ClearDomainEvents();

        return Result.Success(cart.Id.Value);
    }
}
EOF

cat > "$APP_DIR/ShoppingCart/Commands/RemoveItemFromCartCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ShoppingCart;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.ShoppingCart.Commands;

public sealed class RemoveItemFromCartCommandHandler(
    ICartRepository cartRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<RemoveItemFromCartCommand, Result>
{
    public async Task<Result> Handle(RemoveItemFromCartCommand request, CancellationToken cancellationToken)
    {
        var cartIdResult = CartId.Create(request.CartId);
        if (cartIdResult.IsFailure)
            return Result.Failure(cartIdResult.Error);

        var productIdResult = ProductId.Create(request.ProductId);
        if (productIdResult.IsFailure)
            return Result.Failure(productIdResult.Error);

        var cart = await cartRepository.GetByIdAsync(cartIdResult.Value, cancellationToken);
        if (cart is null)
            return Result.Failure("Cart not found.", ErrorType.NotFound);

        var removeResult = cart.RemoveItem(productIdResult.Value);
        if (removeResult.IsFailure)
            return removeResult;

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
EOF

cat > "$APP_DIR/ShoppingCart/Commands/UpdateCartItemQuantityCommandHandler.cs" << 'EOF'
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
EOF

cat > "$APP_DIR/ShoppingCart/Commands/ClearCartCommandHandler.cs" << 'EOF'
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
EOF

cat > "$APP_DIR/ShoppingCart/Commands/ConvertCartToOrderCommandHandler.cs" << 'EOF'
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
EOF

cat > "$APP_DIR/ShoppingCart/Queries/GetCartByIdQueryHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.ShoppingCart.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ShoppingCart;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.ShoppingCart.Queries;

public sealed class GetCartByIdQueryHandler(ICartRepository cartRepository)
    : IRequestHandler<GetCartByIdQuery, Result<CartDto>>
{
    public async Task<Result<CartDto>> Handle(GetCartByIdQuery request, CancellationToken cancellationToken)
    {
        var cartIdResult = CartId.Create(request.CartId);
        if (cartIdResult.IsFailure)
            return Result.Failure<CartDto>(cartIdResult.Error);

        var cart = await cartRepository.GetByIdAsync(cartIdResult.Value, cancellationToken);
        if (cart is null)
            return Result.Failure<CartDto>("Cart not found.", ErrorType.NotFound);

        return Result.Success(CartMapper.ToDto(cart));
    }
}
EOF

cat > "$APP_DIR/ShoppingCart/Queries/GetActiveCartByCustomerQueryHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.ShoppingCart.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ShoppingCart;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.ShoppingCart.Queries;

public sealed class GetActiveCartByCustomerQueryHandler(ICartRepository cartRepository)
    : IRequestHandler<GetActiveCartByCustomerQuery, Result<CartDto>>
{
    public async Task<Result<CartDto>> Handle(GetActiveCartByCustomerQuery request, CancellationToken cancellationToken)
    {
        var customerIdResult = CustomerId.Create(request.CustomerId);
        if (customerIdResult.IsFailure)
            return Result.Failure<CartDto>(customerIdResult.Error);

        var cart = await cartRepository.GetActiveByCustomerAsync(customerIdResult.Value, cancellationToken);
        if (cart is null)
            return Result.Failure<CartDto>("No active cart found for this customer.", ErrorType.NotFound);

        return Result.Success(CartMapper.ToDto(cart));
    }
}
EOF

cat > "$APP_DIR/Payments/Commands/InitiatePaymentCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Payments.Commands;

public sealed class InitiatePaymentCommandHandler(
    IOrderRepository orderRepository,
    IPaymentRepository paymentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<InitiatePaymentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(InitiatePaymentCommand request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure<Guid>(orderIdResult.Error);

        var order = await orderRepository.GetByIdAsync(orderIdResult.Value, cancellationToken);
        if (order is null)
            return Result.Failure<Guid>("Order not found.", ErrorType.NotFound);

        if (order.Status != OrderStatus.Pending)
            return Result.Failure<Guid>($"Payment can only be initiated for pending orders. Current status: {order.Status}.");

        var existingPayment = await paymentRepository.GetByOrderIdAsync(orderIdResult.Value, cancellationToken);
        if (existingPayment is not null && existingPayment.Status == PaymentStatus.Initiated)
            return Result.Failure<Guid>("A payment is already in progress for this order.", ErrorType.Conflict);

        var payment = Payment.Initiate(orderIdResult.Value, order.Total);

        await paymentRepository.AddAsync(payment, cancellationToken);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return Result.Failure<Guid>(commitResult.Error, commitResult.ErrorType);

        await eventPublisher.PublishAsync(payment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(payment.DomainEvents, cancellationToken);
        payment.ClearDomainEvents();

        return Result.Success(payment.Id);
    }
}
EOF

cat > "$APP_DIR/Payments/Commands/ConfirmPaymentCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Payments;

namespace NexusCommerce.Application.Payments.Commands;

public sealed class ConfirmPaymentCommandHandler(
    IPaymentRepository paymentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<ConfirmPaymentCommand, Result>
{
    public async Task<Result> Handle(ConfirmPaymentCommand request, CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetByIdAsync(request.PaymentId, cancellationToken);
        if (payment is null)
            return Result.Failure("Payment not found.", ErrorType.NotFound);

        var confirmResult = payment.Confirm(request.TransactionId);
        if (confirmResult.IsFailure)
            return confirmResult;

        paymentRepository.Update(payment);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(payment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(payment.DomainEvents, cancellationToken);
        payment.ClearDomainEvents();

        return Result.Success();
    }
}
EOF

cat > "$APP_DIR/Payments/Commands/FailPaymentCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Payments;

namespace NexusCommerce.Application.Payments.Commands;

public sealed class FailPaymentCommandHandler(
    IPaymentRepository paymentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<FailPaymentCommand, Result>
{
    public async Task<Result> Handle(FailPaymentCommand request, CancellationToken cancellationToken)
    {
        var payment = await paymentRepository.GetByIdAsync(request.PaymentId, cancellationToken);
        if (payment is null)
            return Result.Failure("Payment not found.", ErrorType.NotFound);

        var failResult = payment.Fail(request.FailureReason);
        if (failResult.IsFailure)
            return failResult;

        paymentRepository.Update(payment);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(payment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(payment.DomainEvents, cancellationToken);
        payment.ClearDomainEvents();

        return Result.Success();
    }
}
EOF

cat > "$APP_DIR/Payments/Queries/GetPaymentByOrderIdQueryHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Payments.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Payments.Queries;

public sealed class GetPaymentByOrderIdQueryHandler(IPaymentRepository paymentRepository)
    : IRequestHandler<GetPaymentByOrderIdQuery, Result<PaymentDto>>
{
    public async Task<Result<PaymentDto>> Handle(GetPaymentByOrderIdQuery request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure<PaymentDto>(orderIdResult.Error);

        var payment = await paymentRepository.GetByOrderIdAsync(orderIdResult.Value, cancellationToken);
        if (payment is null)
            return Result.Failure<PaymentDto>("Payment not found for this order.", ErrorType.NotFound);

        var dto = new PaymentDto(
            payment.Id,
            payment.OrderId.Value,
            payment.Amount.Amount,
            payment.Amount.Currency,
            payment.Status.ToString(),
            payment.TransactionId,
            payment.FailureReason,
            payment.InitiatedAt,
            payment.ResolvedAt);

        return Result.Success(dto);
    }
}
EOF

cat > "$APP_DIR/Catalog/Commands/ChangeProductPriceCommandHandler.cs" << 'EOF'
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
EOF

cat > "$APP_DIR/Catalog/Commands/ReplenishProductStockCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Catalog.Commands;

public sealed class ReplenishProductStockCommandHandler(
    IProductRepository productRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<ReplenishProductStockCommand, Result>
{
    public async Task<Result> Handle(ReplenishProductStockCommand request, CancellationToken cancellationToken)
    {
        var idResult = ProductId.Create(request.ProductId);
        if (idResult.IsFailure)
            return Result.Failure(idResult.Error);

        var product = await productRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (product is null)
            return Result.Failure("Product not found.", ErrorType.NotFound);

        var replenishResult = product.ReplenishStock(request.Amount);
        if (replenishResult.IsFailure)
            return replenishResult;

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
EOF

cat > "$APP_DIR/Catalog/Commands/DeactivateProductCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Catalog.Commands;

public sealed class DeactivateProductCommandHandler(
    IProductRepository productRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<DeactivateProductCommand, Result>
{
    public async Task<Result> Handle(DeactivateProductCommand request, CancellationToken cancellationToken)
    {
        var idResult = ProductId.Create(request.ProductId);
        if (idResult.IsFailure)
            return Result.Failure(idResult.Error);

        var product = await productRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (product is null)
            return Result.Failure("Product not found.", ErrorType.NotFound);

        var deactivateResult = product.Deactivate();
        if (deactivateResult.IsFailure)
            return deactivateResult;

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
EOF

cat > "$APP_DIR/Catalog/Queries/GetProductByIdQueryHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Catalog.DTOs;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Catalog.Queries;

public sealed class GetProductByIdQueryHandler(IProductRepository productRepository)
    : IRequestHandler<GetProductByIdQuery, Result<ProductDto>>
{
    public async Task<Result<ProductDto>> Handle(GetProductByIdQuery request, CancellationToken cancellationToken)
    {
        var idResult = ProductId.Create(request.ProductId);
        if (idResult.IsFailure)
            return Result.Failure<ProductDto>(idResult.Error);

        var product = await productRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (product is null)
            return Result.Failure<ProductDto>("Product not found.", ErrorType.NotFound);

        return Result.Success(ProductMapper.ToDto(product));
    }
}
EOF

cat > "$APP_DIR/Customers/Commands/RegisterCustomerCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Customers.Commands;

public sealed class RegisterCustomerCommandHandler(
    ICustomerRepository customerRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<RegisterCustomerCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(RegisterCustomerCommand request, CancellationToken cancellationToken)
    {
        var emailResult = Email.Create(request.Email);
        if (emailResult.IsFailure)
            return Result.Failure<Guid>(emailResult.Error);

        var existingCustomer = await customerRepository.GetByEmailAsync(emailResult.Value, cancellationToken);
        if (existingCustomer is not null)
            return Result.Failure<Guid>("A customer with this email is already registered.", ErrorType.Conflict);

        var customerResult = Customer.Create(request.Name, emailResult.Value);
        if (customerResult.IsFailure)
            return Result.Failure<Guid>(customerResult.Error);

        var customer = customerResult.Value;

        await customerRepository.AddAsync(customer, cancellationToken);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return Result.Failure<Guid>(commitResult.Error, commitResult.ErrorType);

        await eventPublisher.PublishAsync(customer.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(customer.DomainEvents, cancellationToken);
        customer.ClearDomainEvents();

        return Result.Success(customer.Id.Value);
    }
}
EOF

cat > "$APP_DIR/Customers/Commands/ChangeCustomerEmailCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Customers.Commands;

public sealed class ChangeCustomerEmailCommandHandler(
    ICustomerRepository customerRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<ChangeCustomerEmailCommand, Result>
{
    public async Task<Result> Handle(ChangeCustomerEmailCommand request, CancellationToken cancellationToken)
    {
        var idResult = CustomerId.Create(request.CustomerId);
        if (idResult.IsFailure)
            return Result.Failure(idResult.Error);

        var customer = await customerRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (customer is null)
            return Result.Failure("Customer not found.", ErrorType.NotFound);

        var emailResult = Email.Create(request.NewEmail);
        if (emailResult.IsFailure)
            return Result.Failure(emailResult.Error);

        var existingCustomer = await customerRepository.GetByEmailAsync(emailResult.Value, cancellationToken);
        if (existingCustomer is not null && existingCustomer.Id != customer.Id)
            return Result.Failure("A customer with this email is already registered.", ErrorType.Conflict);

        var changeResult = customer.ChangeEmail(emailResult.Value);
        if (changeResult.IsFailure)
            return changeResult;

        customerRepository.Update(customer);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(customer.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(customer.DomainEvents, cancellationToken);
        customer.ClearDomainEvents();

        return Result.Success();
    }
}
EOF

cat > "$APP_DIR/Customers/Queries/GetCustomerByIdQueryHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Customers.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Customers.Queries;

public sealed class GetCustomerByIdQueryHandler(ICustomerRepository customerRepository)
    : IRequestHandler<GetCustomerByIdQuery, Result<CustomerDto>>
{
    public async Task<Result<CustomerDto>> Handle(GetCustomerByIdQuery request, CancellationToken cancellationToken)
    {
        var idResult = CustomerId.Create(request.CustomerId);
        if (idResult.IsFailure)
            return Result.Failure<CustomerDto>(idResult.Error);

        var customer = await customerRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (customer is null)
            return Result.Failure<CustomerDto>("Customer not found.", ErrorType.NotFound);

        return Result.Success(CustomerMapper.ToDto(customer));
    }
}
EOF

cat > "$APP_DIR/Customers/Queries/GetCustomerByEmailQueryHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Customers.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Customers.Queries;

public sealed class GetCustomerByEmailQueryHandler(ICustomerRepository customerRepository)
    : IRequestHandler<GetCustomerByEmailQuery, Result<CustomerDto>>
{
    public async Task<Result<CustomerDto>> Handle(GetCustomerByEmailQuery request, CancellationToken cancellationToken)
    {
        var emailResult = Email.Create(request.Email);
        if (emailResult.IsFailure)
            return Result.Failure<CustomerDto>(emailResult.Error);

        var customer = await customerRepository.GetByEmailAsync(emailResult.Value, cancellationToken);
        if (customer is null)
            return Result.Failure<CustomerDto>("Customer not found.", ErrorType.NotFound);

        return Result.Success(CustomerMapper.ToDto(customer));
    }
}
EOF

cat > "$APP_DIR/Pricing/Commands/CreatePercentageDiscountPromotionCommandHandler.cs" << 'EOF'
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
EOF

cat > "$APP_DIR/Pricing/Commands/CreateFixedAmountDiscountPromotionCommandHandler.cs" << 'EOF'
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
EOF

cat > "$APP_DIR/Pricing/Commands/ActivatePromotionCommandHandler.cs" << 'EOF'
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
EOF

cat > "$APP_DIR/Pricing/Commands/DeactivatePromotionCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Pricing.Commands;

public sealed class DeactivatePromotionCommandHandler(
    IPromotionRepository promotionRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<DeactivatePromotionCommand, Result>
{
    public async Task<Result> Handle(DeactivatePromotionCommand request, CancellationToken cancellationToken)
    {
        var idResult = PromotionId.Create(request.PromotionId);
        if (idResult.IsFailure)
            return Result.Failure(idResult.Error);

        var promotion = await promotionRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (promotion is null)
            return Result.Failure("Promotion not found.", ErrorType.NotFound);

        var deactivateResult = promotion.Deactivate();
        if (deactivateResult.IsFailure)
            return deactivateResult;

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
EOF

cat > "$APP_DIR/Pricing/Queries/GetPromotionByCodeQueryHandler.cs" << 'EOF'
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
EOF

cat > "$APP_DIR/Shipping/Commands/CreateShipmentCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Shipping.Commands;

public sealed class CreateShipmentCommandHandler(
    IShipmentRepository shipmentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<CreateShipmentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateShipmentCommand request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure<Guid>(orderIdResult.Error);

        var existingShipment = await shipmentRepository.GetByOrderIdAsync(orderIdResult.Value, cancellationToken);
        if (existingShipment is not null)
            return Result.Failure<Guid>("A shipment already exists for this order.", ErrorType.Conflict);

        var shipmentResult = Shipment.Create(orderIdResult.Value, request.DeliveryAddress, request.WeightKg);
        if (shipmentResult.IsFailure)
            return Result.Failure<Guid>(shipmentResult.Error);

        var shipment = shipmentResult.Value;

        await shipmentRepository.AddAsync(shipment, cancellationToken);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return Result.Failure<Guid>(commitResult.Error, commitResult.ErrorType);

        await eventPublisher.PublishAsync(shipment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(shipment.DomainEvents, cancellationToken);
        shipment.ClearDomainEvents();

        return Result.Success(shipment.Id.Value);
    }
}
EOF

cat > "$APP_DIR/Shipping/Commands/DispatchShipmentCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Shipping.Commands;

public sealed class DispatchShipmentCommandHandler(
    IShipmentRepository shipmentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<DispatchShipmentCommand, Result>
{
    public async Task<Result> Handle(DispatchShipmentCommand request, CancellationToken cancellationToken)
    {
        var idResult = ShipmentId.Create(request.ShipmentId);
        if (idResult.IsFailure)
            return Result.Failure(idResult.Error);

        var shipment = await shipmentRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (shipment is null)
            return Result.Failure("Shipment not found.", ErrorType.NotFound);

        var dispatchResult = shipment.Dispatch(request.Carrier, request.TrackingCode);
        if (dispatchResult.IsFailure)
            return dispatchResult;

        shipmentRepository.Update(shipment);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(shipment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(shipment.DomainEvents, cancellationToken);
        shipment.ClearDomainEvents();

        return Result.Success();
    }
}
EOF

cat > "$APP_DIR/Shipping/Commands/MarkShipmentInTransitCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Shipping.Commands;

public sealed class MarkShipmentInTransitCommandHandler(
    IShipmentRepository shipmentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<MarkShipmentInTransitCommand, Result>
{
    public async Task<Result> Handle(MarkShipmentInTransitCommand request, CancellationToken cancellationToken)
    {
        var idResult = ShipmentId.Create(request.ShipmentId);
        if (idResult.IsFailure)
            return Result.Failure(idResult.Error);

        var shipment = await shipmentRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (shipment is null)
            return Result.Failure("Shipment not found.", ErrorType.NotFound);

        var result = shipment.MarkInTransit();
        if (result.IsFailure)
            return result;

        shipmentRepository.Update(shipment);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(shipment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(shipment.DomainEvents, cancellationToken);
        shipment.ClearDomainEvents();

        return Result.Success();
    }
}
EOF

cat > "$APP_DIR/Shipping/Commands/MarkShipmentDeliveredCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Shipping.Commands;

public sealed class MarkShipmentDeliveredCommandHandler(
    IShipmentRepository shipmentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<MarkShipmentDeliveredCommand, Result>
{
    public async Task<Result> Handle(MarkShipmentDeliveredCommand request, CancellationToken cancellationToken)
    {
        var idResult = ShipmentId.Create(request.ShipmentId);
        if (idResult.IsFailure)
            return Result.Failure(idResult.Error);

        var shipment = await shipmentRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (shipment is null)
            return Result.Failure("Shipment not found.", ErrorType.NotFound);

        var result = shipment.MarkAsDelivered();
        if (result.IsFailure)
            return result;

        shipmentRepository.Update(shipment);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(shipment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(shipment.DomainEvents, cancellationToken);
        shipment.ClearDomainEvents();

        return Result.Success();
    }
}
EOF

cat > "$APP_DIR/Shipping/Commands/MarkShipmentFailedCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Shipping.Commands;

public sealed class MarkShipmentFailedCommandHandler(
    IShipmentRepository shipmentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<MarkShipmentFailedCommand, Result>
{
    public async Task<Result> Handle(MarkShipmentFailedCommand request, CancellationToken cancellationToken)
    {
        var idResult = ShipmentId.Create(request.ShipmentId);
        if (idResult.IsFailure)
            return Result.Failure(idResult.Error);

        var shipment = await shipmentRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (shipment is null)
            return Result.Failure("Shipment not found.", ErrorType.NotFound);

        var result = shipment.MarkAsFailed(request.Reason);
        if (result.IsFailure)
            return result;

        shipmentRepository.Update(shipment);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(shipment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(shipment.DomainEvents, cancellationToken);
        shipment.ClearDomainEvents();

        return Result.Success();
    }
}
EOF

cat > "$APP_DIR/Shipping/Queries/GetShipmentByOrderIdQueryHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Shipping.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Shipping.Queries;

public sealed class GetShipmentByOrderIdQueryHandler(IShipmentRepository shipmentRepository)
    : IRequestHandler<GetShipmentByOrderIdQuery, Result<ShipmentDto>>
{
    public async Task<Result<ShipmentDto>> Handle(GetShipmentByOrderIdQuery request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure<ShipmentDto>(orderIdResult.Error);

        var shipment = await shipmentRepository.GetByOrderIdAsync(orderIdResult.Value, cancellationToken);
        if (shipment is null)
            return Result.Failure<ShipmentDto>("Shipment not found for this order.", ErrorType.NotFound);

        return Result.Success(ShipmentMapper.ToDto(shipment));
    }
}
EOF

dotnet build "$DOMAIN_PROJ"
dotnet build "$APP_PROJ"
dotnet build "$API_PROJ"