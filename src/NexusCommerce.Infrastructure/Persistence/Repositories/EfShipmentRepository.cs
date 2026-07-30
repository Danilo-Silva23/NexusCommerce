using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Repositories;

public sealed class EfShipmentRepository(AppDbContext dbContext) : IShipmentRepository
{
    public async Task<Shipment?> GetByIdAsync(ShipmentId id, CancellationToken cancellationToken = default) =>
        await dbContext.Shipments.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task<Shipment?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken = default) =>
        await dbContext.Shipments.FirstOrDefaultAsync(s => s.OrderId == orderId, cancellationToken);

    public async Task<Shipment?> GetByTrackingCodeAsync(string trackingCode, CancellationToken cancellationToken = default) =>
        await dbContext.Shipments.FirstOrDefaultAsync(s => s.TrackingCode == trackingCode, cancellationToken);

    public async Task AddAsync(Shipment aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Shipments.AddAsync(aggregate, cancellationToken);

    public void Update(Shipment aggregate) => dbContext.Shipments.Update(aggregate);

    public void Remove(Shipment aggregate) => dbContext.Shipments.Remove(aggregate);
}
