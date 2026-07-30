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
