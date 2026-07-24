using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Shipping;

public sealed class Shipment : AggregateRoot<ShipmentId>
{
    private const decimal MaxWeightKg = 1000m;

    public OrderId OrderId { get; private set; } = null!;

    /// <summary>Snapshot do endereço de entrega no momento da criação — não referencia Order.</summary>
    public Address DeliveryAddress { get; private set; } = null!;
    public decimal WeightKg { get; private set; }
    public ShipmentStatus Status { get; private set; }
    public string? Carrier { get; private set; }
    public string? TrackingCode { get; private set; }
    public string? FailureReason { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? DispatchedAt { get; private set; }
    public DateTime? DeliveredAt { get; private set; }

    private Shipment() { }

    private Shipment(ShipmentId id, OrderId orderId, Address deliveryAddress, decimal weightKg) : base(id)
    {
        OrderId = orderId;
        DeliveryAddress = deliveryAddress;
        WeightKg = weightKg;
        Status = ShipmentStatus.Pending;
        CreatedAt = DateTime.UtcNow;
    }

    public static Result<Shipment> Create(OrderId orderId, Address deliveryAddress, decimal weightKg)
    {
        if (weightKg <= 0)
            return Result.Failure<Shipment>("Weight must be greater than zero.");

        if (weightKg > MaxWeightKg)
            return Result.Failure<Shipment>($"Weight exceeds the maximum of {MaxWeightKg:N0}kg supported by standard carriers.");

        var shipment = new Shipment(ShipmentId.New(), orderId, deliveryAddress, weightKg);
        shipment.AddDomainEvent(new ShipmentCreatedEvent(shipment.Id, orderId));
        return Result.Success(shipment);
    }

    /// <summary>Transportadora coletou o pacote e um código de rastreio foi emitido (via ACL).</summary>
    public Result Dispatch(string carrier, string trackingCode)
    {
        if (Status != ShipmentStatus.Pending)
            return Result.Failure($"Only pending shipments can be dispatched. Current status: {Status}.");

        if (string.IsNullOrWhiteSpace(carrier))
            return Result.Failure("Carrier is required.");

        if (string.IsNullOrWhiteSpace(trackingCode))
            return Result.Failure("Tracking code is required.");

        Carrier = carrier.Trim();
        TrackingCode = trackingCode.Trim();
        Status = ShipmentStatus.Dispatched;
        DispatchedAt = DateTime.UtcNow;

        AddDomainEvent(new ShipmentDispatchedEvent(Id, OrderId, Carrier, TrackingCode));
        return Result.Success();
    }

    /// <summary>Atualização recebida via webhook/ACL da transportadora — pacote saiu para entrega.</summary>
    public Result MarkInTransit()
    {
        if (Status != ShipmentStatus.Dispatched)
            return Result.Failure($"Only dispatched shipments can transition to in-transit. Current status: {Status}.");

        Status = ShipmentStatus.InTransit;
        AddDomainEvent(new ShipmentInTransitEvent(Id, OrderId));
        return Result.Success();
    }

    public Result MarkAsDelivered()
    {
        if (Status is not (ShipmentStatus.Dispatched or ShipmentStatus.InTransit))
            return Result.Failure($"Cannot mark as delivered a shipment with status {Status}.");

        Status = ShipmentStatus.Delivered;
        DeliveredAt = DateTime.UtcNow;

        AddDomainEvent(new ShipmentDeliveredEvent(Id, OrderId, DeliveredAt.Value));
        return Result.Success();
    }

    public Result MarkAsFailed(string reason)
    {
        if (Status == ShipmentStatus.Delivered)
            return Result.Failure("Cannot fail a shipment that has already been delivered.");

        if (Status == ShipmentStatus.Failed)
            return Result.Failure("Shipment has already been marked as failed.");

        if (string.IsNullOrWhiteSpace(reason))
            return Result.Failure("Failure reason is required.");

        Status = ShipmentStatus.Failed;
        FailureReason = reason.Trim();

        AddDomainEvent(new ShipmentFailedEvent(Id, OrderId, FailureReason));
        return Result.Success();
    }
}
