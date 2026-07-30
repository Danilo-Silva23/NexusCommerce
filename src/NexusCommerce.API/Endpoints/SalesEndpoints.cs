using MediatR;
using NexusCommerce.Api.Common;
using NexusCommerce.Application.Sales.Commands;
using NexusCommerce.Application.Sales.Queries;

namespace NexusCommerce.Api.Endpoints;

public sealed record CreateOrderItemRequest(Guid ProductId, int Quantity);

public sealed record CreateOrderRequest(Guid CustomerId, AddressRequest ShippingAddress, List<CreateOrderItemRequest> Items);

public sealed record CancelOrderRequest(string Reason);

public static class SalesEndpoints
{
    public static void MapSalesEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/orders").WithTags("Sales");

        group.MapPost("/", async (CreateOrderRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var addressResult = request.ShippingAddress.ToDomain();
            if (addressResult.IsFailure)
                return Results.BadRequest(new ErrorResponse(addressResult.Error));

            var command = new CreateOrderCommand(
                request.CustomerId,
                addressResult.Value,
                request.Items.Select(i => new OrderItemRequest(i.ProductId, i.Quantity)).ToList());

            var result = await sender.Send(command, cancellationToken);

            return result.IsSuccess
                ? Results.Created($"/api/orders/{result.Value}", new { orderId = result.Value })
                : Results.BadRequest(new ErrorResponse(result.Error));
        });

        group.MapPost("/{orderId:guid}/confirm", async (Guid orderId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new ConfirmOrderCommand(orderId), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapPost("/{orderId:guid}/cancel", async (Guid orderId, CancelOrderRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new CancelOrderCommand(orderId, request.Reason), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapGet("/{orderId:guid}", async (Guid orderId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new GetOrderByIdQuery(orderId), cancellationToken);
            return result.ToHttpResult();
        });
    }
}
