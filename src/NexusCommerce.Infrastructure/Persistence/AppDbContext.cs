using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ShoppingCart;

namespace NexusCommerce.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<Promotion> Promotions => Set<Promotion>();
    public DbSet<Shipment> Shipments => Set<Shipment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
