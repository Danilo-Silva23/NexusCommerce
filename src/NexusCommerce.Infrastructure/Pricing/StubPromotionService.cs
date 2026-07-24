using Microsoft.Extensions.Logging;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Pricing;

/// <summary>
/// Stub de IPromotionService que consome o agregado Promotion diretamente
/// via IPromotionRepository. Roda IN-PROCESS (sem chamada HTTP).
///
/// CORREÇÃO (auditoria 2026-07-21): CalculateDiscountAsync agora é puramente
/// de leitura — não persiste nada. ConfirmUsageAsync é o único método que
/// muda estado (RegisterUsage + CommitAsync), e é responsabilidade do caller
/// chamá-lo apenas após o Order que usa o desconto já estar persistido.
/// </summary>
public sealed class StubPromotionService(
    IPromotionRepository promotionRepository,
    IUnitOfWork unitOfWork,
    ILogger<StubPromotionService> logger) : IPromotionService
{
    public async Task<Result<Money>> CalculateDiscountAsync(
        Money orderTotal,
        string promotionCode,
        CancellationToken cancellationToken = default)
    {
        var promotion = await promotionRepository.GetByCodeAsync(promotionCode, cancellationToken);
        if (promotion is null)
        {
            logger.LogDebug("Promotion code {Code} not found.", promotionCode);
            return Result.Failure<Money>($"Promotion code '{promotionCode}' not found.");
        }

        var discountResult = promotion.ApplyDiscount(orderTotal, DateTime.UtcNow);
        if (discountResult.IsFailure)
        {
            logger.LogDebug(
                "Promotion {Code} could not be applied: {Error}",
                promotionCode,
                discountResult.Error);
        }

        return discountResult;
    }

    public async Task<Result> ConfirmUsageAsync(string promotionCode, CancellationToken cancellationToken = default)
    {
        var promotion = await promotionRepository.GetByCodeAsync(promotionCode, cancellationToken);
        if (promotion is null)
        {
            logger.LogWarning("Cannot confirm usage: promotion code {Code} not found.", promotionCode);
            return Result.Failure($"Promotion code '{promotionCode}' not found.");
        }

        var usageResult = promotion.RegisterUsage();
        if (usageResult.IsFailure)
        {
            logger.LogWarning(
                "Cannot confirm usage for promotion {Code}: {Error}",
                promotionCode,
                usageResult.Error);
            return usageResult;
        }

        promotionRepository.Update(promotion);
        await unitOfWork.CommitAsync(cancellationToken);

        return Result.Success();
    }
}
