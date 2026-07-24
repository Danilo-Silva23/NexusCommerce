using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Common;

/// <summary>
/// Handler in-process de um Domain Event. Cada implementação roda no MESMO
/// processo, em geral após o CommitAsync do agregado que publicou o evento.
///
/// Por que uma interface nossa (em vez de MediatR INotificationHandler):
/// o Domain não pode depender de MediatR (Clean Architecture — Domain é puro).
/// Mantemos IDomainEvent como contrato do Domain, e esta interface como
/// contrato da Application. O dispatcher resolve handler-por-tipo via
/// IServiceProvider — sem acoplamento a MediatR para Domain Events.
///
/// Contrato de execução:
///   - Cada handler roda sequencialmente (ordem = ordem dos subscribers).
///   - Exceções propagam (fail-fast). Caller decide se compensa.
///   - Handlers devem ser idempotentes (podem rodar mais de uma vez em retries).
/// </summary>
public interface IDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken = default);
}
