using MediatR;
using NexusCommerce.Api.Common;
using NexusCommerce.Application.Catalog.Commands;
using NexusCommerce.Application.Catalog.Queries;

namespace NexusCommerce.Api.Endpoints;

public sealed record CreateProductRequest(string Name, decimal Price, string Currency, int InitialStock);
public sealed record ChangeProductPriceRequest(decimal NewPrice, string Currency);
public sealed record ReplenishProductStockRequest(int Amount);

public static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products").WithTags("Catalog");

        group.MapPost("/", async (CreateProductRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(
                new CreateProductCommand(request.Name, request.Price, request.Currency, request.InitialStock),
                cancellationToken);

            return result.IsSuccess
                ? Results.Created($"/api/products/{result.Value}", new { productId = result.Value })
                : Results.BadRequest(new ErrorResponse(result.Error));
        });

        group.MapPut("/{productId:guid}/price", async (Guid productId, ChangeProductPriceRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new ChangeProductPriceCommand(productId, request.NewPrice, request.Currency), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapPost("/{productId:guid}/replenish", async (Guid productId, ReplenishProductStockRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new ReplenishProductStockCommand(productId, request.Amount), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapPost("/{productId:guid}/deactivate", async (Guid productId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new DeactivateProductCommand(productId), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapGet("/active", async (ISender sender, CancellationToken cancellationToken) =>
        {
            var products = await sender.Send(new GetActiveProductsQuery(), cancellationToken);
            return Results.Ok(products);
        });

        group.MapGet("/{productId:guid}", async (Guid productId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new GetProductByIdQuery(productId), cancellationToken);
            return result.ToHttpResult();
        });
    }
}
