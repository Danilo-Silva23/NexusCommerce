using System.Text.Json;
using Microsoft.Extensions.Logging;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Infrastructure.Messaging;

/// <summary>
/// Implementação PLACEHOLDER de IEventPublisher — só loga os eventos como
/// JSON, não publica de verdade em lugar nenhum. Satisfaz a interface para
/// o sistema funcionar fim-a-fim sem exigir credenciais AWS reais para
/// rodar localmente.
///
/// NÃO é a implementação de produção. A stack documentada usa AWS SNS/SQS,
/// mas a integração real (AWSSDK.SimpleNotificationService, ARNs de tópico,
/// serialização versionada do Published Language) ainda não foi construída
/// — não há ambiente AWS disponível pra validar contra ele nesta rodada.
/// </summary>
public sealed class LoggingEventPublisher(ILogger<LoggingEventPublisher> logger) : IEventPublisher
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = false };

    public Task PublishAsync(IReadOnlyList<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        foreach (var domainEvent in domainEvents)
        {
            var payload = JsonSerializer.Serialize(domainEvent, domainEvent.GetType(), SerializerOptions);
            logger.LogInformation(
                "[IntegrationEvent] {EventType} ({EventId}): {Payload}",
                domainEvent.GetType().Name,
                domainEvent.EventId,
                payload);
        }

        return Task.CompletedTask;
    }
}
