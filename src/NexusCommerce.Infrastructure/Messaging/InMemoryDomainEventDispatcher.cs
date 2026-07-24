using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Infrastructure.Messaging;

/// <summary>
/// Implementação in-process do IDomainEventDispatcher. Usa IServiceProvider
/// para resolver handlers por tipo — sem dependência de MediatR para
/// Domain Events (MediatR continua sendo usado para Commands/Queries).
///
/// Comportamento:
///   - Resolve todos os IDomainEventHandler&lt;T&gt; registrados no container.
///   - Roda sequencialmente (ordem = ordem de registro do DI).
///   - Se nenhum handler for encontrado, loga em Debug e segue.
///   - Se um handler falhar, propaga a exceção (fail-fast).
/// </summary>
public sealed class InMemoryDomainEventDispatcher(
    IServiceProvider serviceProvider,
    ILogger<InMemoryDomainEventDispatcher> logger) : IDomainEventDispatcher
{
    public async Task DispatchAsync(IReadOnlyList<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        foreach (var domainEvent in domainEvents)
        {
            var eventType = domainEvent.GetType();
            logger.LogDebug(
                "Dispatching domain event {EventType} ({EventId})",
                eventType.Name,
                domainEvent.EventId);

            var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(eventType);
            var handlers = serviceProvider.GetServices(handlerType);

            var handlerCount = 0;
            foreach (var handler in handlers)
            {
                handlerCount++;
                var method = handlerType.GetMethod(nameof(IDomainEventHandler<IDomainEvent>.HandleAsync));
                if (method is null)
                {
                    logger.LogError(
                        "Handler {HandlerType} does not implement IDomainEventHandler.HandleAsync.",
                        handler!.GetType().Name);
                    continue;
                }

                var task = (Task)method.Invoke(handler, new object[] { domainEvent, cancellationToken })!;
                await task;
            }

            if (handlerCount == 0)
                logger.LogDebug(
                    "No in-process handlers found for domain event {EventType}.",
                    eventType.Name);
        }
    }
}
