using NexusCommerce.Domain.Shipping;

namespace NexusCommerce.Application.Shipping.DTOs;

public sealed record ShipmentDto(
    Guid Id,
    Guid OrderId,
    string Status,
    string? Carrier,
    string? TrackingCode,
    string? FailureReason,
    decimal WeightKg,
    DateTime CreatedAt,
    DateTime? DispatchedAt,
    DateTime? DeliveredAt
);

internal static class ShipmentMapper
{
    public static ShipmentDto ToDto(Shipment shipment) => new(
        shipment.Id.Value,
        shipment.OrderId.Value,
        shipment.Status.ToString(),
        shipment.Carrier,
        shipment.TrackingCode,
        shipment.FailureReason,
        shipment.WeightKg,
        shipment.CreatedAt,
        shipment.DispatchedAt,
        shipment.DeliveredAt);
}
