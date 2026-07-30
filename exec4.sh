#!/bin/bash
set -e

DOMAIN_PROJ=$(find . -iname "NexusCommerce.Domain.csproj" | head -n 1)
APP_PROJ=$(find . -iname "NexusCommerce.Application.csproj" | head -n 1)
INFRA_PROJ=$(find . -iname "NexusCommerce.Infrastructure.csproj" | head -n 1)
API_PROJ=$(find . -iname "NexusCommerce.Api.csproj" | head -n 1)

if [ -z "$DOMAIN_PROJ" ] || [ -z "$APP_PROJ" ] || [ -z "$INFRA_PROJ" ] || [ -z "$API_PROJ" ]; then
  echo "Um dos 4 projetos não foi encontrado. Rode a partir da raiz da solution."
  echo "Domain: $DOMAIN_PROJ | Application: $APP_PROJ | Infrastructure: $INFRA_PROJ | Api: $API_PROJ"
  exit 1
fi

API_DIR=$(dirname "$API_PROJ")

mkdir -p "$API_DIR/Common" "$API_DIR/Endpoints"

# =========================================================
# Referências e pacotes da API
# =========================================================

dotnet add "$API_PROJ" reference "$DOMAIN_PROJ" || true
dotnet add "$API_PROJ" reference "$APP_PROJ" || true
dotnet add "$API_PROJ" reference "$INFRA_PROJ" || true
dotnet add "$API_PROJ" package MediatR
dotnet add "$API_PROJ" package Microsoft.AspNetCore.OpenApi

# =========================================================
# Remove os artefatos do template (não falha se não existirem)
# =========================================================

rm -f "$API_DIR/WeatherForecast.cs"
rm -f "$API_DIR/Controllers/WeatherForecastController.cs"
rmdir "$API_DIR/Controllers" 2>/dev/null || true

# =========================================================
# Common — AddressRequest (bind de JSON -> Address via factory)
# =========================================================

cat > "$API_DIR/Common/AddressRequest.cs" << 'EOF'
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Api.Common;

/// <summary>
/// Address não pode ser bindado direto de JSON (construtor privado, só
/// criado via Address.Create). Este DTO existe só pra atravessar a
/// fronteira HTTP e virar Address logo no início do endpoint.
/// </summary>
public sealed record AddressRequest(
    string Street,
    string Number,
    string Neighborhood,
    string City,
    string State,
    string ZipCode)
{
    public Result<Address> ToDomain() => Address.Create(Street, Number, Neighborhood, City, State, ZipCode);
}
EOF

# =========================================================
# Common — ResultHttpExtensions (Result/Result<T> -> IResult)
# =========================================================

cat > "$API_DIR/Common/ResultHttpExtensions.cs" << 'EOF'
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Api.Common;

public sealed record ErrorResponse(string Error);

/// <summary>
/// SIMPLIFICAÇÃO DELIBERADA: Result.Failure sempre vira 400 Bad Request.
/// Result carrega só uma string de erro, sem categoria (not-found vs
/// conflito vs validação) — então não dá pra mapear pra 404/409 de forma
/// confiável sem inventar um parsing frágil de string. Fazer isso direito
/// (404 pra "not found", 409 pra conflito de concorrência, 400 só pra
/// validação) exigiria enriquecer Result com um código/categoria de erro,
/// o que tocaria dezenas de arquivos de Domain/Application — não fiz isso
/// agora sem avisar antes. Ver débito no rodapé da entrega.
/// </summary>
public static class ResultHttpExtensions
{
    public static IResult ToHttpResult(this Result result) =>
        result.IsSuccess ? Results.NoContent() : Results.BadRequest(new ErrorResponse(result.Error));

    public static IResult ToHttpResult<T>(this Result<T> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : Results.BadRequest(new ErrorResponse(result.Error));
}
EOF

# =========================================================
# Endpoints — Sales
# =========================================================

cat > "$API_DIR/Endpoints/SalesEndpoints.cs" << 'EOF'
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
EOF

# =========================================================
# Endpoints — ShoppingCart
# =========================================================

cat > "$API_DIR/Endpoints/ShoppingCartEndpoints.cs" << 'EOF'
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
EOF

# =========================================================
# Endpoints — Payments
# =========================================================

cat > "$API_DIR/Endpoints/PaymentsEndpoints.cs" << 'EOF'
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
EOF

# =========================================================
# Endpoints — Catalog
# =========================================================

cat > "$API_DIR/Endpoints/CatalogEndpoints.cs" << 'EOF'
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
EOF

# =========================================================
# Endpoints — Customers
# =========================================================

cat > "$API_DIR/Endpoints/CustomersEndpoints.cs" << 'EOF'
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
EOF

# =========================================================
# Endpoints — Pricing
# =========================================================

cat > "$API_DIR/Endpoints/PricingEndpoints.cs" << 'EOF'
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
EOF

# =========================================================
# Endpoints — Shipping
# =========================================================

cat > "$API_DIR/Endpoints/ShippingEndpoints.cs" << 'EOF'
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
EOF

# =========================================================
# Program.cs — substitui o template inteiro
# =========================================================

cat > "$API_DIR/Program.cs" << 'EOF'
using NexusCommerce.Api.Endpoints;
using NexusCommerce.Application.Common;
using NexusCommerce.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(IUnitOfWork).Assembly));
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapSalesEndpoints();
app.MapShoppingCartEndpoints();
app.MapPaymentsEndpoints();
app.MapCatalogEndpoints();
app.MapCustomersEndpoints();
app.MapPricingEndpoints();
app.MapShippingEndpoints();

app.Run();
EOF

# =========================================================
# appsettings.Development.json — connection string com o nome
# real do seu banco (nexus_commerce, com underscore)
# =========================================================

cat > "$API_DIR/appsettings.Development.json" << 'EOF'
{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning",
      "Microsoft.EntityFrameworkCore": "Information"
    }
  },
  "ConnectionStrings": {
    "NexusCommerceDb": "Host=localhost;Port=5432;Database=nexus_commerce;Username=postgres;Password=336356"
  }
}
EOF

dotnet build "$DOMAIN_PROJ"
dotnet build "$APP_PROJ"
dotnet build "$INFRA_PROJ"
dotnet build "$API_PROJ"
