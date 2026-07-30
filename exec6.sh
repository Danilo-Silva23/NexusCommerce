#!/bin/bash
set -e

APP_PROJ=$(find . -iname "NexusCommerce.Application.csproj" | head -n 1)
if [ -z "$APP_PROJ" ]; then
  echo "Application não encontrada. Rode a partir da raiz da solution."
  exit 1
fi
APP_DIR=$(dirname "$APP_PROJ")

# =========================================================
# CATALOG — CreateProductCommandHandler
# =========================================================

cat > "$APP_DIR/Catalog/Commands/CreateProductCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Catalog.Commands;

public sealed class CreateProductCommandHandler(
    IProductRepository productRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<CreateProductCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateProductCommand request, CancellationToken cancellationToken)
    {
        var priceResult = MoneyFactory.Create(request.Price, request.Currency);
        if (priceResult.IsFailure)
            return Result.Failure<Guid>(priceResult.Error);

        var productResult = Product.Create(request.Name, priceResult.Value, request.InitialStock);
        if (productResult.IsFailure)
            return Result.Failure<Guid>(productResult.Error);

        var product = productResult.Value;

        await productRepository.AddAsync(product, cancellationToken);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return Result.Failure<Guid>(commitResult.Error);

        await eventPublisher.PublishAsync(product.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(product.DomainEvents, cancellationToken);
        product.ClearDomainEvents();

        return Result.Success(product.Id.Value);
    }
}
EOF

# =========================================================
# SALES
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
            return Result.Failure<Guid>("Customer not found.");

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
                return Result.Failure<Guid>($"Product {itemRequest.ProductId} not found.");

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
            return Result.Failure<Guid>(commitResult.Error);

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
            return Result.Failure("Order not found.");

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
            return Result.Failure("Order not found.");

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

# =========================================================
# SALES — PaymentConfirmedEventHandler (event handler, sem Result de retorno)
# =========================================================

cat > "$APP_DIR/Sales/EventHandlers/PaymentConfirmedEventHandler.cs" << 'EOF'
using Microsoft.Extensions.Logging;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Sales;

namespace NexusCommerce.Application.Sales.EventHandlers;

/// <summary>
/// Reage a PaymentConfirmedEvent confirmando o Order correspondente.
///
/// CORREÇÃO (fechando Débito #3 aqui também): commit agora usa
/// CommitOrConflictAsync. Um conflito de concorrência neste ponto (Order
/// alterado por outra operação entre o GetWithItemsAsync e este commit)
/// entra na MESMA categoria de "não pôde confirmar" que já existia pra
/// order.Confirm() falhar — LogError + necessidade de reconciliação manual,
/// sem retry automático.
/// </summary>
public sealed class PaymentConfirmedEventHandler(
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher,
    ILogger<PaymentConfirmedEventHandler> logger) : IDomainEventHandler<PaymentConfirmedEvent>
{
    public async Task HandleAsync(PaymentConfirmedEvent notification, CancellationToken cancellationToken)
    {
        var order = await orderRepository.GetWithItemsAsync(notification.OrderId, cancellationToken);
        if (order is null)
        {
            logger.LogError(
                "Order {OrderId} not found while processing PaymentConfirmedEvent for payment {PaymentId}.",
                notification.OrderId,
                notification.PaymentId);
            throw new InvalidOperationException(
                $"Order {notification.OrderId} not found while processing PaymentConfirmedEvent.");
        }

        var confirmResult = order.Confirm();
        if (confirmResult.IsFailure)
        {
            logger.LogError(
                "Payment {PaymentId} was confirmed but order {OrderId} could not be auto-confirmed: {Error}. Manual reconciliation required.",
                notification.PaymentId,
                order.Id,
                confirmResult.Error);
            return;
        }

        orderRepository.Update(order);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
        {
            logger.LogError(
                "Payment {PaymentId} was confirmed but order {OrderId} could not be committed due to a concurrency conflict: {Error}. Manual reconciliation required.",
                notification.PaymentId,
                order.Id,
                commitResult.Error);
            return;
        }

        await eventPublisher.PublishAsync(order.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(order.DomainEvents, cancellationToken);
        order.ClearDomainEvents();

        logger.LogInformation(
            "Order {OrderId} auto-confirmed after payment {PaymentId}.",
            order.Id,
            notification.PaymentId);
    }
}
EOF

# =========================================================
# SHOPPINGCART
# =========================================================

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
            return Result.Failure<Guid>("Product not found.");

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
            return Result.Failure<Guid>(commitResult.Error);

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
            return Result.Failure("Cart not found.");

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
            return Result.Failure("Cart not found.");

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
            return Result.Failure("Cart not found.");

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

# =========================================================
# SHOPPINGCART — ConvertCartToOrderCommandHandler (2 commits diretos,
# tratamento assimétrico: conflito no Order = falha do Command;
# conflito no Cart = best-effort, mesma categoria de ConfirmUsageAsync)
# =========================================================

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

/// <summary>
/// Orquestra o checkout: converte um Cart em um Order, com desconto de
/// cupom opcional. Toca DOIS Aggregate Roots (Cart e Order) — Regra de
/// Ouro #2 exige uma chamada de CommitAsync por agregado.
///
/// CORREÇÃO (fechando Débito #3 aqui): os dois commits diretos deste
/// handler (Order e Cart) agora checam conflito de concorrência, mas com
/// tratamento ASSIMÉTRICO, de propósito:
///   - Conflito no commit do Order (transação 1) → falha o Command inteiro.
///     Nada mais aconteceu ainda, é seguro abortar.
///   - Conflito no commit do Cart (transação 3) → NÃO falha o Command. O
///     Order já foi criado com sucesso; devolver falha aqui mentiria pro
///     cliente dizendo que o pedido não foi criado. Vira best-effort/log,
///     mesma categoria de ConfirmUsageAsync (transação 2) já era.
/// </summary>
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
            return Result.Failure<Guid>("Cart not found.");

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
                return Result.Failure<Guid>($"Product {cartItem.ProductId.Value} is no longer available.");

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

        // Transação 1 — Order. Conflito aqui FALHA o Command inteiro (nada
        // mais foi persistido ainda, é seguro abortar).
        await orderRepository.AddAsync(order, cancellationToken);

        var orderCommitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (orderCommitResult.IsFailure)
            return Result.Failure<Guid>(orderCommitResult.Error);

        await eventPublisher.PublishAsync(order.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(order.DomainEvents, cancellationToken);
        order.ClearDomainEvents();

        // Transação 2 — confirma uso do cupom. Best-effort desde a correção
        // anterior: falha aqui não desfaz o Order já criado.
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

        // Transação 3 — Cart. Conflito aqui é best-effort pela MESMA razão:
        // o Order já existe, retornar falha mentiria pro cliente.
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

# =========================================================
# PAYMENTS
# =========================================================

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
            return Result.Failure<Guid>("Order not found.");

        if (order.Status != OrderStatus.Pending)
            return Result.Failure<Guid>($"Payment can only be initiated for pending orders. Current status: {order.Status}.");

        var existingPayment = await paymentRepository.GetByOrderIdAsync(orderIdResult.Value, cancellationToken);
        if (existingPayment is not null && existingPayment.Status == PaymentStatus.Initiated)
            return Result.Failure<Guid>("A payment is already in progress for this order.");

        var payment = Payment.Initiate(orderIdResult.Value, order.Total);

        await paymentRepository.AddAsync(payment, cancellationToken);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return Result.Failure<Guid>(commitResult.Error);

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
            return Result.Failure("Payment not found.");

        var confirmResult = payment.Confirm(request.TransactionId);
        if (confirmResult.IsFailure)
            return confirmResult;

        paymentRepository.Update(payment);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(payment.DomainEvents, cancellationToken);

        // Dispara in-process: PaymentConfirmedEventHandler chama order.Confirm().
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
            return Result.Failure("Payment not found.");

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

# =========================================================
# CUSTOMERS
# =========================================================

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
            return Result.Failure<Guid>("A customer with this email is already registered.");

        var customerResult = Customer.Create(request.Name, emailResult.Value);
        if (customerResult.IsFailure)
            return Result.Failure<Guid>(customerResult.Error);

        var customer = customerResult.Value;

        await customerRepository.AddAsync(customer, cancellationToken);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return Result.Failure<Guid>(commitResult.Error);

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
            return Result.Failure("Customer not found.");

        var emailResult = Email.Create(request.NewEmail);
        if (emailResult.IsFailure)
            return Result.Failure(emailResult.Error);

        var existingCustomer = await customerRepository.GetByEmailAsync(emailResult.Value, cancellationToken);
        if (existingCustomer is not null && existingCustomer.Id != customer.Id)
            return Result.Failure("A customer with this email is already registered.");

        var changeResult = customer.ChangeEmail(emailResult.Value);
        if (changeResult.IsFailure)
            return changeResult;

        customerRepository.Update(customer);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        // NOTA (ainda não corrigida): Customer.ChangeEmail não dispara nenhum
        // Domain Event — PublishAsync/DispatchAsync abaixo são no-ops hoje.
        await eventPublisher.PublishAsync(customer.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(customer.DomainEvents, cancellationToken);
        customer.ClearDomainEvents();

        return Result.Success();
    }
}
EOF

# =========================================================
# PRICING
# =========================================================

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
            return Result.Failure<Guid>($"Promotion code '{request.Code}' already exists.");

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
            return Result.Failure<Guid>(commitResult.Error);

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
            return Result.Failure<Guid>($"Promotion code '{request.Code}' already exists.");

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
            return Result.Failure<Guid>(commitResult.Error);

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
            return Result.Failure("Promotion not found.");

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
            return Result.Failure("Promotion not found.");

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

# =========================================================
# SHIPPING
# =========================================================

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
            return Result.Failure<Guid>("A shipment already exists for this order.");

        var shipmentResult = Shipment.Create(orderIdResult.Value, request.DeliveryAddress, request.WeightKg);
        if (shipmentResult.IsFailure)
            return Result.Failure<Guid>(shipmentResult.Error);

        var shipment = shipmentResult.Value;

        await shipmentRepository.AddAsync(shipment, cancellationToken);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return Result.Failure<Guid>(commitResult.Error);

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
            return Result.Failure("Shipment not found.");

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
            return Result.Failure("Shipment not found.");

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
            return Result.Failure("Shipment not found.");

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
            return Result.Failure("Shipment not found.");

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

dotnet build "$APP_PROJ"