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
/// Orquestra o passo 2 do fluxo de checkout: converte um Cart em um Order.
/// Toca DOIS Aggregate Roots (Cart e Order) — Regra de Ouro #2 exige uma
/// chamada de CommitAsync por agregado, nunca uma única transação cobrindo
/// os dois.
///
/// CORREÇÃO (auditoria 2026-07-21): antes, o desconto calculado por
/// IPromotionService era descartado (nunca chegava a Order.Total — Débito
/// #4) e o uso do cupom era confirmado ANTES do Order existir (podendo
/// "gastar" um cupom de um checkout que falhasse depois). Agora:
///   1. CalculateDiscountAsync roda ANTES de qualquer persistência (só leitura).
///   2. Se houver desconto válido, order.ApplyDiscount(...) é chamado em
///      memória, ANTES do primeiro commit — então o Order já nasce persistido
///      com o total correto.
///   3. Transação 1: persiste Order (já com desconto, se houver).
///   4. Transação 2: confirma o uso do cupom — só acontece DEPOIS que o
///      Order da transação 1 já está garantidamente persistido.
///   5. Transação 3: persiste Cart (marcado Converted).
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

        // Valida elegibilidade (Active, não expirado, não vazio) ANTES de tocar no Order.
        // Nada é persistido se essa checagem falhar — só há mutação em memória até aqui.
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

            // Preço é lido fresco do Catalog (product.Price), não do snapshot do carrinho:
            // "cópia no momento da compra" (Regra de Ouro #1) é o instante do checkout.
            var addItemResult = order.AddItem(cartItem.ProductId, product.Name, product.Price, cartItem.Quantity);
            if (addItemResult.IsFailure)
                return Result.Failure<Guid>(addItemResult.Error);
        }

        // Cupom promocional: cálculo é só leitura (sem side-effect). Cupom
        // inválido/expirado é ignorado silenciosamente por design — o
        // cliente prossegue sem desconto em vez de ter o checkout bloqueado.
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
                {
                    // Erro de programador/invariante (moeda incompatível, total maior
                    // que o original) — não é uma falha de negócio do cupom em si.
                    return Result.Failure<Guid>(applyDiscountResult.Error);
                }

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

        // Transação 1 — persiste o aggregate Order (já com o desconto, se houver).
        await orderRepository.AddAsync(order, cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);
        await eventPublisher.PublishAsync(order.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(order.DomainEvents, cancellationToken);
        order.ClearDomainEvents();

        // Transação 2 — confirma o uso do cupom SÓ DEPOIS que o Order já está
        // persistido. Se isso falhar, o Order já criado NÃO é revertido (best-effort;
        // reconciliação completa é roadmap do Débito #3/Outbox).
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

        // Transação 3 — persiste o aggregate Cart, já marcado Converted em memória.
        cartRepository.Update(cart);
        await unitOfWork.CommitAsync(cancellationToken);
        await eventPublisher.PublishAsync(cart.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(cart.DomainEvents, cancellationToken);
        cart.ClearDomainEvents();

        return Result.Success(order.Id.Value);
    }
}
