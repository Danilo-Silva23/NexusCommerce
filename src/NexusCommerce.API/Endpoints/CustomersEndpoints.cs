using MediatR;
using NexusCommerce.Api.Common;
using NexusCommerce.Application.Customers.Commands;
using NexusCommerce.Application.Customers.Queries;

namespace NexusCommerce.Api.Endpoints;

public sealed record RegisterCustomerRequest(string Name, string Email);
public sealed record ChangeCustomerEmailRequest(string NewEmail);

public static class CustomersEndpoints
{
    public static void MapCustomersEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/customers").WithTags("Customers");

        group.MapPost("/", async (RegisterCustomerRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new RegisterCustomerCommand(request.Name, request.Email), cancellationToken);

            return result.IsSuccess
                ? Results.Created($"/api/customers/{result.Value}", new { customerId = result.Value })
                : Results.BadRequest(new ErrorResponse(result.Error));
        });

        group.MapPut("/{customerId:guid}/email", async (Guid customerId, ChangeCustomerEmailRequest request, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new ChangeCustomerEmailCommand(customerId, request.NewEmail), cancellationToken);
            return result.ToHttpResult();
        });

        // Query string (?email=...) em vez de segmento de rota — evita
        // problemas de encoding com '@' e '.' no path.
        group.MapGet("/by-email", async (string email, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new GetCustomerByEmailQuery(email), cancellationToken);
            return result.ToHttpResult();
        });

        group.MapGet("/{customerId:guid}", async (Guid customerId, ISender sender, CancellationToken cancellationToken) =>
        {
            var result = await sender.Send(new GetCustomerByIdQuery(customerId), cancellationToken);
            return result.ToHttpResult();
        });
    }
}
