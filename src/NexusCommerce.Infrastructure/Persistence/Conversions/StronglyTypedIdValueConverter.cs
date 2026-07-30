using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace NexusCommerce.Infrastructure.Persistence.Conversions;

/// <summary>
/// Converte entre Guid (coluna do banco) e um Value Object de ID fortemente
/// tipado (CustomerId, ProductId, OrderId, CartId, PromotionId, ShipmentId).
///
/// Na leitura, chama TId.Create(guid).Value sem checar IsFailure de propósito:
/// o dado já foi validado no momento da escrita. Se aparecer um Guid vazio/
/// corrompido no banco, é um problema técnico de integridade de dados — a
/// exception de .Value é o comportamento correto aqui (Result é para regra de
/// negócio, não para dado corrompido na infraestrutura).
/// </summary>
public sealed class StronglyTypedIdValueConverter<TId> : ValueConverter<TId, Guid>
    where TId : notnull
{
    public StronglyTypedIdValueConverter(Func<TId, Guid> toGuid, Func<Guid, TId> fromGuid)
        : base(id => toGuid(id), guid => fromGuid(guid))
    {
    }
}
