using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Common;

/// <summary>
/// Publica Domain Events como Integration Events (AWS SNS/SQS) — sempre chamado
/// DEPOIS de IUnitOfWork.CommitAsync, nunca antes (Regra de Ouro #6).
/// </summary>
public interface IEventPublisher
{
    Task PublishAsync(IReadOnlyList<IDomainEvent> domainEvents, CancellationToken cancellationToken = default);
}
