using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Tests.Fakes;

internal sealed class FakeEventPublisher : IEventPublisher
{
    public List<IDomainEvent> PublishedEvents { get; } = new();

    public Task PublishAsync(IReadOnlyList<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        PublishedEvents.AddRange(domainEvents);
        return Task.CompletedTask;
    }
}
