using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Tests.Fakes;

internal sealed class FakeDomainEventDispatcher : IDomainEventDispatcher
{
    public List<IDomainEvent> DispatchedEvents { get; } = new();

    public Task DispatchAsync(IReadOnlyList<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        DispatchedEvents.AddRange(domainEvents);
        return Task.CompletedTask;
    }
}
