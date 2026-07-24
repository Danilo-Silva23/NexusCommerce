using MediatR;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.ShoppingCart.Commands;

/// <summary>
/// ConvertCartToOrderCommand com suporte opcional a cupom promocional.
///
/// PromotionCode é opcional (string?): null/vazio significa "sem cupom".
/// Quando fornecido, o handler chama IPromotionService.ApplyDiscountAsync.
/// Cupom inválido/expirado é IGNORADO silenciosamente (não falha o checkout)
/// — o cliente pode prosseguir sem desconto. Esta política é deliberada
/// (UX commerce padrão) e pode ser revisada se a regra de negócio exigir
/// falha explícita.
/// </summary>
public sealed record ConvertCartToOrderCommand(
    Guid CartId,
    Address ShippingAddress,
    string? PromotionCode = null) : IRequest<Result<Guid>>;
