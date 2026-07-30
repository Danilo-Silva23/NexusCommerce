using MediatR;
using NexusCommerce.Api.Common;
using NexusCommerce.Application.Payments.Commands;
using NexusCommerce.Application.Payments.Queries;

namespace NexusCommerce.Api.Endpoints;

public sealed record InitiatePaymentRequest(Guid OrderId);
public sealed record ConfirmPaymentRequest(string TransactionId);
public sealed record FailPaymentRequest(string FailureReason);

public static class PaymentsEndpoints
{
    public static void MapPaymentsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/payments").WithTags("Payments");

        group.MapPost("/", async (InitiatePaymentRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new InitiatePaymentCommand(request.OrderId), cancellationToken);

            return result.IsSuccess
                ? Results.Created($"/api/payments/{result.Value}", new { paymentId = result.Value })
                : Results.BadRequest(new ErrorResponse(result.Error));
        });

        group.MapPost("/{paymentId:guid}/confirm", async (Guid paymentId, ConfirmPaymentRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new ConfirmPaymentCommand(paymentId, request.TransactionId), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapPost("/{paymentId:guid}/fail", async (Guid paymentId, FailPaymentRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new FailPaymentCommand(paymentId, request.FailureReason), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapGet("/order/{orderId:guid}", async (Guid orderId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new GetPaymentByOrderIdQuery(orderId), cancellationToken);
            return result.ToHttpResult();
        });
    }
}
