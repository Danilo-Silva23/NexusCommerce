using MediatR;
using NexusCommerce.Api.Common;
using NexusCommerce.Application.Shipping.Commands;
using NexusCommerce.Application.Shipping.Queries;

namespace NexusCommerce.Api.Endpoints;

public sealed record CreateShipmentRequest(Guid OrderId, AddressRequest DeliveryAddress, decimal WeightKg);
public sealed record DispatchShipmentRequest(string Carrier, string TrackingCode);
public sealed record MarkShipmentFailedRequest(string Reason);

public static class ShippingEndpoints
{
    public static void MapShippingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/shipments").WithTags("Shipping");

        group.MapPost("/", async (CreateShipmentRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var addressResult = request.DeliveryAddress.ToDomain();
            if (addressResult.IsFailure)
                return Results.BadRequest(new ErrorResponse(addressResult.Error));

            var command = new CreateShipmentCommand(request.OrderId, addressResult.Value, request.WeightKg);
            var result = await sender.Send(command, cancellationToken);

            return result.IsSuccess
                ? Results.Created($"/api/shipments/{result.Value}", new { shipmentId = result.Value })
                : Results.BadRequest(new ErrorResponse(result.Error));
        });

        group.MapPost("/{shipmentId:guid}/dispatch", async (Guid shipmentId, DispatchShipmentRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new DispatchShipmentCommand(shipmentId, request.Carrier, request.TrackingCode), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapPost("/{shipmentId:guid}/in-transit", async (Guid shipmentId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new MarkShipmentInTransitCommand(shipmentId), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapPost("/{shipmentId:guid}/delivered", async (Guid shipmentId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new MarkShipmentDeliveredCommand(shipmentId), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapPost("/{shipmentId:guid}/failed", async (Guid shipmentId, MarkShipmentFailedRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new MarkShipmentFailedCommand(shipmentId, request.Reason), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapGet("/order/{orderId:guid}", async (Guid orderId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new GetShipmentByOrderIdQuery(orderId), cancellationToken);
            return result.ToHttpResult();
        });
    }
}
