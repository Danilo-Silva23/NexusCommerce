using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Common;

/// <summary>
/// Despacha Domain Events para handlers in-process (mesmo AppDomain, sem
/// serialização). Cada handler roda dentro de sua própria transação —
/// exatamente um Aggregate Root por CommitAsync (Regra de Ouro #2).
///
/// Convenção de uso no Command Handler:
///   1. _unitOfWork.CommitAsync(ct);        // persiste o agregado que mudou
///   2. _eventPublisher.PublishAsync(events, ct);  // publica Integration Events (SNS/SQS)
///   3. _domainEventDispatcher.DispatchAsync(events, ct);  // roda efeitos colaterais locais
///   4. aggregate.ClearDomainEvents();
///
/// Trade-off: in-process = acoplamento temporal (se o handler falhar, o
/// agregado já foi persistido). Para compensação entre contextos, usa-se
/// IEventPublisher (assíncrono, retryable, persistente). Handlers locais
/// devem ser idempotentes.
/// </summary>
public interface IDomainEventDispatcher
{
    Task DispatchAsync(IReadOnlyList<IDomainEvent> domainEvents, CancellationToken cancellationToken = default);
}
