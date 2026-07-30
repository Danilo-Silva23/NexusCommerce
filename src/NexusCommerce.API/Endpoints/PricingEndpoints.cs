using MediatR;
using NexusCommerce.Api.Common;
using NexusCommerce.Application.Pricing.Commands;
using NexusCommerce.Application.Pricing.Queries;

namespace NexusCommerce.Api.Endpoints;

public sealed record CreatePercentagePromotionRequest(
    string Code,
    decimal Percentage,
    DateTime ValidFrom,
    DateTime ValidUntil,
    decimal? MinimumOrderAmount,
    string? MinimumOrderCurrency,
    int? UsageLimit);

public sealed record CreateFixedAmountPromotionRequest(
    string Code,
    decimal FixedAmount,
    string Currency,
    DateTime ValidFrom,
    DateTime ValidUntil,
    decimal? MinimumOrderAmount,
    int? UsageLimit);

public static class PricingEndpoints
{
    public static void MapPricingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/promotions").WithTags("Pricing");

        group.MapPost("/percentage", async (CreatePercentagePromotionRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new CreatePercentageDiscountPromotionCommand(
                request.Code,
                request.Percentage,
                request.ValidFrom,
                request.ValidUntil,
                request.MinimumOrderAmount,
                request.MinimumOrderCurrency,
                request.UsageLimit);

            var result = await sender.Send(command, cancellationToken);

            return result.IsSuccess
                ? Results.Created($"/api/promotions/{request.Code}", new { promotionId = result.Value })
                : Results.BadRequest(new ErrorResponse(result.Error));
        });

        group.MapPost("/fixed-amount", async (CreateFixedAmountPromotionRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new CreateFixedAmountDiscountPromotionCommand(
                request.Code,
                request.FixedAmount,
                request.Currency,
                request.ValidFrom,
                request.ValidUntil,
                request.MinimumOrderAmount,
                request.UsageLimit);

            var result = await sender.Send(command, cancellationToken);

            return result.IsSuccess
                ? Results.Created($"/api/promotions/{request.Code}", new { promotionId = result.Value })
                : Results.BadRequest(new ErrorResponse(result.Error));
        });

        group.MapPost("/{promotionId:guid}/activate", async (Guid promotionId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new ActivatePromotionCommand(promotionId), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapPost("/{promotionId:guid}/deactivate", async (Guid promotionId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new DeactivatePromotionCommand(promotionId), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapGet("/{code}", async (string code, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new GetPromotionByCodeQuery(code), cancellationToken);
            return result.ToHttpResult();
        });
    }
}
