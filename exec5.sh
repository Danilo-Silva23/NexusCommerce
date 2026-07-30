#!/bin/bash
set -e

APP_PROJ=$(find . -iname "NexusCommerce.Application.csproj" | head -n 1)
if [ -z "$APP_PROJ" ]; then
  echo "Application não encontrada. Rode a partir da raiz da solution."
  exit 1
fi
APP_DIR=$(dirname "$APP_PROJ")

# =========================================================
# 1) Extensão compartilhada: CommitOrConflictAsync
#
# Transforma o bool "cru" de IUnitOfWork.CommitAsync (que hoje é ignorado
# em TODO handler do projeto) num Result que o handler já sabe checar.
# =========================================================

cat > "$APP_DIR/Common/UnitOfWorkExtensions.cs" << 'EOF'
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Common;

/// <summary>
/// Fecha (parcialmente — ver nota abaixo) o Débito #3: IUnitOfWork.CommitAsync
/// já retorna false quando EfUnitOfWork captura um DbUpdateConcurrencyException
/// (dois updates concorrentes colidindo no AggregateRoot.Version), mas até
/// agora TODO handler do projeto ignorava esse bool — a detecção existia no
/// banco, mas nada reagia a ela.
///
/// CommitOrConflictAsync vira esse bool num Result, que os handlers já sabem
/// propagar (mesmo padrão de qualquer outra falha de negócio).
///
/// NÃO faz retry automático — apenas transforma o conflito detectado numa
/// falha explícita que o caller (hoje: outro request do cliente) precisa
/// tentar de novo. Retry automático dentro do handler é um passo further
/// que não dei aqui, pra não mudar o comportamento de "read fresh, tenta
/// uma vez" que já existia implicitamente.
/// </summary>
public static class UnitOfWorkExtensions
{
    private const string ConcurrencyConflictMessage =
        "The record was modified by another operation before this change could be saved. Please retry the request.";

    public static async Task<Result> CommitOrConflictAsync(this IUnitOfWork unitOfWork, CancellationToken cancellationToken = default)
    {
        var committed = await unitOfWork.CommitAsync(cancellationToken);
        return committed ? Result.Success() : Result.Failure(ConcurrencyConflictMessage);
    }
}
EOF

# =========================================================
# 2) Handlers de Product — os únicos que de fato mutam o
#    aggregate onde o Débito #3 (corrida de estoque) vive.
# =========================================================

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
            return Result.Failure("Product not found.");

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
            return Result.Failure("Product not found.");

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
            return Result.Failure("Product not found.");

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

# =========================================================
# 3) OrderCreatedEventHandler — o handler que de fato FAZ a
#    reserva de estoque (o núcleo do Débito #3). Cada commit
#    dentro do loop (reserva, release, cancel) agora checa
#    conflito de concorrência.
# =========================================================

cat > "$APP_DIR/Sales/EventHandlers/OrderCreatedEventHandler.cs" << 'EOF'
using Microsoft.Extensions.Logging;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Sales.EventHandlers;

/// <summary>
/// Reage a OrderCreatedEvent reservando estoque para cada item do pedido.
///
/// CORREÇÃO (fechando o Débito #3, parte 2): cada commit dentro do loop de
/// reserva agora usa CommitOrConflictAsync. Se dois OrderCreatedEventHandler
/// concorrentes tentarem reservar o MESMO Product ao mesmo tempo, o segundo
/// a commitar recebe um conflito de concorrência (Version desatualizado) em
/// vez de sobrescrever silenciosamente a reserva do primeiro (lost update).
/// Um conflito aqui entra na MESMA lista de "failures" que insuficiência de
/// estoque — resulta na mesma compensação (libera o que já reservou, cancela
/// o Order) em vez de deixar o pedido em estado inconsistente.
///
/// Isso fecha o Débito #3 na parte de DETECÇÃO+REAÇÃO. O que ainda não existe
/// é retry automático (o cliente precisa tentar de novo o checkout) — ver
/// nota em UnitOfWorkExtensions.
/// </summary>
public sealed class OrderCreatedEventHandler(
    IOrderRepository orderRepository,
    IProductRepository productRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher,
    ILogger<OrderCreatedEventHandler> logger) : IDomainEventHandler<OrderCreatedEvent>
{
    public async Task HandleAsync(OrderCreatedEvent notification, CancellationToken cancellationToken)
    {
        var order = await orderRepository.GetWithItemsAsync(notification.OrderId, cancellationToken);
        if (order is null)
        {
            logger.LogError(
                "Order {OrderId} not found while processing OrderCreatedEvent.",
                notification.OrderId);
            throw new InvalidOperationException(
                $"Order {notification.OrderId} not found while processing OrderCreatedEvent.");
        }

        var reservedInThisRun = new List<(Product Product, Quantity Quantity)>();
        var failures = new List<string>();

        foreach (var item in order.Items)
        {
            var product = await productRepository.GetByIdAsync(item.ProductId, cancellationToken);
            if (product is null)
            {
                failures.Add($"Product {item.ProductId} not found.");
                logger.LogWarning(
                    "Product {ProductId} not found while reserving stock for order {OrderId}.",
                    item.ProductId,
                    order.Id);
                continue;
            }

            var reserveResult = product.ReserveStock(order.Id, item.Quantity);
            if (reserveResult.IsFailure)
            {
                failures.Add($"Product {item.ProductId}: {reserveResult.Error}");
                logger.LogWarning(
                    "Failed to reserve stock for product {ProductId} in order {OrderId}: {Error}",
                    item.ProductId,
                    order.Id,
                    reserveResult.Error);
                continue;
            }

            productRepository.Update(product);

            var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
            if (commitResult.IsFailure)
            {
                // Conflito de concorrência: outro processo alterou este Product
                // entre o GetByIdAsync e este commit. Trata como mais uma falha
                // de reserva — entra na mesma compensação no final do método.
                failures.Add($"Product {item.ProductId}: {commitResult.Error}");
                logger.LogWarning(
                    "Concurrency conflict reserving stock for product {ProductId} in order {OrderId}: {Error}",
                    item.ProductId,
                    order.Id,
                    commitResult.Error);
                continue;
            }

            await eventPublisher.PublishAsync(product.DomainEvents, cancellationToken);
            await domainEventDispatcher.DispatchAsync(product.DomainEvents, cancellationToken);
            product.ClearDomainEvents();

            reservedInThisRun.Add((product, item.Quantity));
        }

        if (failures.Count == 0)
            return;

        logger.LogError(
            "Order {OrderId} failed to reserve stock for {FailureCount} item(s); compensating (releasing reservations and cancelling order).",
            order.Id,
            failures.Count);

        foreach (var (product, quantity) in reservedInThisRun)
        {
            var releaseResult = product.ReleaseStock(order.Id, quantity);
            if (releaseResult.IsFailure)
            {
                logger.LogError(
                    "Compensation failed: could not release stock for product {ProductId} on order {OrderId}: {Error}",
                    product.Id,
                    order.Id,
                    releaseResult.Error);
                continue;
            }

            productRepository.Update(product);

            var releaseCommitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
            if (releaseCommitResult.IsFailure)
            {
                // Compensação em si sofrendo conflito de concorrência é um cenário
                // raro e sério (estoque pode ficar preso reservado indefinidamente
                // pra um pedido que será cancelado). Loga como crítico; não há
                // retry automático nesta fase.
                logger.LogError(
                    "Compensation commit conflict releasing stock for product {ProductId} on order {OrderId}: {Error}",
                    product.Id,
                    order.Id,
                    releaseCommitResult.Error);
                continue;
            }

            await eventPublisher.PublishAsync(product.DomainEvents, cancellationToken);
            await domainEventDispatcher.DispatchAsync(product.DomainEvents, cancellationToken);
            product.ClearDomainEvents();
        }

        var cancelResult = order.Cancel($"Insufficient stock: {string.Join("; ", failures)}");
        if (cancelResult.IsFailure)
        {
            logger.LogError(
                "Could not cancel order {OrderId} after stock reservation failure: {Error}",
                order.Id,
                cancelResult.Error);
            return;
        }

        orderRepository.Update(order);

        var cancelCommitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (cancelCommitResult.IsFailure)
        {
            logger.LogError(
                "Concurrency conflict cancelling order {OrderId} after stock reservation failure: {Error}",
                order.Id,
                cancelCommitResult.Error);
            return;
        }

        await eventPublisher.PublishAsync(order.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(order.DomainEvents, cancellationToken);
        order.ClearDomainEvents();
    }
}
EOF

dotnet build "$APP_PROJ"