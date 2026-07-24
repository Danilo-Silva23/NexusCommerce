using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Shipping;

public interface IShipmentRepository : IRepository<Shipment, ShipmentId>
{
    Task<Shipment?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken = default);
    Task<Shipment?> GetByTrackingCodeAsync(string trackingCode, CancellationToken cancellationToken = default);
}
