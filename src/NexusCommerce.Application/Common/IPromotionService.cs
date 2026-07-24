using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Common;

/// <summary>
/// Porta (interface) para o Bounded Context Pricing. Sales consome esta
/// porta para aplicar cupons no checkout SEM conhecer o agregado Promotion
/// (Regra de Ouro #1: nunca referenciar outro agregado diretamente).
///
/// CORREÇÃO (auditoria 2026-07-21): a versão anterior tinha um único método
/// (ApplyDiscountAsync) que calculava o desconto E persistia o uso do cupom
/// (RegisterUsage + CommitAsync) na mesma chamada — feita a meio do
/// ConvertCartToOrderCommandHandler, ANTES do Order sequer existir. Isso
/// "gastava" um cupom mesmo que o checkout falhasse depois. Agora o cálculo
/// (sem side-effect) e a confirmação de uso (side-effect) são operações
/// separadas — o caller decide QUANDO confirmar o uso, e só deve fazê-lo
/// depois que o Order que se beneficia do desconto já foi commitado.
/// </summary>
public interface IPromotionService
{
    /// <summary>
    /// Calcula o total com desconto aplicado, se o cupom for válido. Idempotente
    /// e sem side-effect — pode ser chamado quantas vezes for necessário sem
    /// consequência (não incrementa uso do cupom).
    /// </summary>
    Task<Result<Money>> CalculateDiscountAsync(Money orderTotal, string promotionCode, CancellationToken cancellationToken = default);

    /// <summary>
    /// Confirma o uso do cupom (incrementa UsageCount, persiste). DEVE ser chamado
    /// somente depois que o Order que usa o desconto já foi commitado com sucesso —
    /// nunca antes, para não consumir um cupom de um checkout que falhou.
    /// </summary>
    Task<Result> ConfirmUsageAsync(string promotionCode, CancellationToken cancellationToken = default);
}
