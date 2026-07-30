using MediatR;
using NexusCommerce.Api.Common;
using NexusCommerce.Application.ShoppingCart.Commands;
using NexusCommerce.Application.ShoppingCart.Queries;

namespace NexusCommerce.Api.Endpoints;

public sealed record AddItemToCartRequest(Guid CustomerId, Guid ProductId, int Quantity);
public sealed record UpdateCartItemQuantityRequest(int Quantity);
public sealed record ConvertCartToOrderRequest(AddressRequest ShippingAddress, string? PromotionCode);

public static class ShoppingCartEndpoints
{
    public static void MapShoppingCartEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/carts").WithTags("ShoppingCart");

        group.MapPost("/items", async (AddItemToCartRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(
                new AddItemToCartCommand(request.CustomerId, request.ProductId, request.Quantity),
                cancellationToken);

            return result.IsSuccess
                ? Results.Ok(new { cartId = result.Value })
                : Results.BadRequest(new ErrorResponse(result.Error));
        });

        group.MapDelete("/{cartId:guid}/items/{productId:guid}", async (Guid cartId, Guid productId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new RemoveItemFromCartCommand(cartId, productId), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapPut("/{cartId:guid}/items/{productId:guid}", async (Guid cartId, Guid productId, UpdateCartItemQuantityRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new UpdateCartItemQuantityCommand(cartId, productId, request.Quantity), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapDelete("/{cartId:guid}", async (Guid cartId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new ClearCartCommand(cartId), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapPost("/{cartId:guid}/convert", async (Guid cartId, ConvertCartToOrderRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var addressResult = request.ShippingAddress.ToDomain();
            if (addressResult.IsFailure)
                return Results.BadRequest(new ErrorResponse(addressResult.Error));

            var command = new ConvertCartToOrderCommand(
                CartId: cartId,
                ShippingAddress: addressResult.Value,
                PromotionCode: request.PromotionCode);

            var result = await sender.Send(command, cancellationToken);

            return result.IsSuccess
                ? Results.Created($"/api/orders/{result.Value}", new { orderId = result.Value })
                : Results.BadRequest(new ErrorResponse(result.Error));
        });

        group.MapGet("/{cartId:guid}", async (Guid cartId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new GetCartByIdQuery(cartId), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapGet("/active/{customerId:guid}", async (Guid customerId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new GetActiveCartByCustomerQuery(customerId), cancellationToken);
            return result.ToHttpResult();
        });
    }
}
