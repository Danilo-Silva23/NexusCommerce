using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ShoppingCart;
using NexusCommerce.Infrastructure.Messaging;
using NexusCommerce.Infrastructure.Persistence;
using NexusCommerce.Infrastructure.Persistence.Repositories;
using NexusCommerce.Infrastructure.Pricing;

namespace NexusCommerce.Infrastructure;

public static class DependencyInjection
{
    /// <summary>
    /// Registra tudo que é responsabilidade da Infrastructure: EF Core/Postgres,
    /// repositórios, IUnitOfWork, IEventPublisher (placeholder), IDomainEventDispatcher
    /// + auto-registro de todo IDomainEventHandler&lt;T&gt; encontrado no assembly da
    /// Application, e IPromotionService.
    ///
    /// NÃO registra MediatR nem os Commands/Queries — isso é responsabilidade do
    /// composition root da API (ainda não construída).
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("NexusCommerceDb")
            ?? throw new InvalidOperationException(
                "Connection string 'NexusCommerceDb' not found. Add it under ConnectionStrings in appsettings.json.");

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

        services.AddScoped<IUnitOfWork, EfUnitOfWork>();

        services.AddScoped<IOrderRepository, EfOrderRepository>();
        services.AddScoped<IProductRepository, EfProductRepository>();
        services.AddScoped<ICustomerRepository, EfCustomerRepository>();
        services.AddScoped<IPaymentRepository, EfPaymentRepository>();
        services.AddScoped<ICartRepository, EfCartRepository>();
        services.AddScoped<IPromotionRepository, EfPromotionRepository>();
        services.AddScoped<IShipmentRepository, EfShipmentRepository>();

        services.AddScoped<IEventPublisher, LoggingEventPublisher>();
        services.AddScoped<IDomainEventDispatcher, InMemoryDomainEventDispatcher>();
        services.AddScoped<IPromotionService, StubPromotionService>();

        RegisterDomainEventHandlers(services);

        return services;
    }

    private static void RegisterDomainEventHandlers(IServiceCollection services)
    {
        // Descoberta automática: qualquer classe no assembly da Application que
        // implemente IDomainEventHandler<T> é registrada para o T correspondente.
        // SEM ISSO, InMemoryDomainEventDispatcher nunca encontra
        // OrderCreatedEventHandler nem PaymentConfirmedEventHandler — o sistema
        // de eventos ficaria em silêncio total, sem nenhum erro (só um LogDebug
        // de "nenhum handler encontrado" por evento).
        var applicationAssembly = typeof(IUnitOfWork).Assembly;

        var handlerRegistrations = applicationAssembly.GetTypes()
            .Where(type => !type.IsAbstract && !type.IsInterface)
            .SelectMany(type => type.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IDomainEventHandler<>))
                .Select(handlerInterface => (HandlerInterface: handlerInterface, Implementation: type)));

        foreach (var (handlerInterface, implementation) in handlerRegistrations)
            services.AddScoped(handlerInterface, implementation);
    }
}
