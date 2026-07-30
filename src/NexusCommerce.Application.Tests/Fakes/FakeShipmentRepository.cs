using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Tests.Fakes;

internal sealed class FakeShipmentRepository : IShipmentRepository
{
    private readonly Dictionary<ShipmentId, Shipment> _shipments = new();

    public void Seed(Shipment shipment) => _shipments[shipment.Id] = shipment;

    public Task<Shipment?> GetByIdAsync(ShipmentId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_shipments.GetValueOrDefault(id));

    public Task<Shipment?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_shipments.Values.FirstOrDefault(s => s.OrderId == orderId));

    public Task<Shipment?> GetByTrackingCodeAsync(string trackingCode, CancellationToken cancellationToken = default) =>
        Task.FromResult(_shipments.Values.FirstOrDefault(s => s.TrackingCode == trackingCode));

    public Task AddAsync(Shipment aggregate, CancellationToken cancellationToken = default)
    {
        _shipments[aggregate.Id] = aggregate;
        return Task.CompletedTask;
    }

    public void Update(Shipment aggregate) => _shipments[aggregate.Id] = aggregate;

    public void Remove(Shipment aggregate) => _shipments.Remove(aggregate.Id);
}
