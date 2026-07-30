#!/bin/bash
set -e

DOMAIN_PROJ=$(find . -iname "NexusCommerce.Domain.csproj" | head -n 1)
APP_PROJ=$(find . -iname "NexusCommerce.Application.csproj" | head -n 1)
INFRA_PROJ=$(find . -iname "NexusCommerce.Infrastructure.csproj" | head -n 1)

if [ -z "$DOMAIN_PROJ" ] || [ -z "$APP_PROJ" ] || [ -z "$INFRA_PROJ" ]; then
  echo "Domain, Application ou Infrastructure não encontrados. Rode a partir da raiz da solution."
  exit 1
fi

DOMAIN_DIR=$(dirname "$DOMAIN_PROJ")
APP_DIR=$(dirname "$APP_PROJ")
INFRA_DIR=$(dirname "$INFRA_PROJ")

mkdir -p "$INFRA_DIR/Persistence/Conversions" "$INFRA_DIR/Persistence/Configurations" "$INFRA_DIR/Persistence/Repositories" "$INFRA_DIR/Messaging" "$INFRA_DIR/Pricing"

# =========================================================
# Pacotes e referências
# =========================================================

dotnet add "$INFRA_PROJ" package Microsoft.EntityFrameworkCore
dotnet add "$INFRA_PROJ" package Npgsql.EntityFrameworkCore.PostgreSQL
dotnet add "$INFRA_PROJ" package Microsoft.EntityFrameworkCore.Design
dotnet add "$INFRA_PROJ" package Microsoft.Extensions.DependencyInjection.Abstractions
dotnet add "$INFRA_PROJ" package Microsoft.Extensions.Configuration.Abstractions
dotnet add "$INFRA_PROJ" package Microsoft.Extensions.Logging.Abstractions || true
dotnet add "$INFRA_PROJ" reference "$DOMAIN_PROJ" || true
dotnet add "$INFRA_PROJ" reference "$APP_PROJ" || true

# =========================================================
# Conversions — Value Converter genérico para IDs fortemente tipados
# =========================================================

cat > "$INFRA_DIR/Persistence/Conversions/StronglyTypedIdValueConverter.cs" << 'EOF'
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace NexusCommerce.Infrastructure.Persistence.Conversions;

/// <summary>
/// Converte entre Guid (coluna do banco) e um Value Object de ID fortemente
/// tipado (CustomerId, ProductId, OrderId, CartId, PromotionId, ShipmentId).
///
/// Na leitura, chama TId.Create(guid).Value sem checar IsFailure de propósito:
/// o dado já foi validado no momento da escrita. Se aparecer um Guid vazio/
/// corrompido no banco, é um problema técnico de integridade de dados — a
/// exception de .Value é o comportamento correto aqui (Result é para regra de
/// negócio, não para dado corrompido na infraestrutura).
/// </summary>
public sealed class StronglyTypedIdValueConverter<TId> : ValueConverter<TId, Guid>
    where TId : notnull
{
    public StronglyTypedIdValueConverter(Func<TId, Guid> toGuid, Func<Guid, TId> fromGuid)
        : base(id => toGuid(id), guid => fromGuid(guid))
    {
    }
}
EOF

# =========================================================
# Configurations — helpers reutilizáveis para VOs "owned"
# =========================================================

cat > "$INFRA_DIR/Persistence/Configurations/OwnedTypeMappingExtensions.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Configurations;

internal static class OwnedTypeMappingExtensions
{
    public static void ConfigureMoney<TOwner>(
        this OwnedNavigationBuilder<TOwner, Money> builder,
        string amountColumnName = "Amount",
        string currencyColumnName = "Currency")
        where TOwner : class
    {
        builder.Property(m => m.Amount)
            .HasColumnName(amountColumnName)
            .HasColumnType("decimal(18,2)")
            .IsRequired();

        builder.Property(m => m.Currency)
            .HasColumnName(currencyColumnName)
            .HasMaxLength(3)
            .IsRequired();
    }

    public static void ConfigureAddress<TOwner>(this OwnedNavigationBuilder<TOwner, Address> builder)
        where TOwner : class
    {
        builder.Property(a => a.Street).HasMaxLength(100).IsRequired();
        builder.Property(a => a.Number).HasMaxLength(10).IsRequired();
        builder.Property(a => a.Neighborhood).HasMaxLength(100).IsRequired();
        builder.Property(a => a.City).HasMaxLength(100).IsRequired();
        builder.Property(a => a.State).HasMaxLength(2).IsRequired();
        builder.Property(a => a.ZipCode).HasMaxLength(8).IsRequired();
    }

    public static void ConfigureEmail<TOwner>(this OwnedNavigationBuilder<TOwner, Email> builder, string columnName = "Email")
        where TOwner : class
    {
        builder.Property(e => e.Value).HasColumnName(columnName).HasMaxLength(254).IsRequired();
    }

    public static void ConfigureQuantity<TOwner>(this OwnedNavigationBuilder<TOwner, Quantity> builder, string columnName = "Quantity")
        where TOwner : class
    {
        builder.Property(q => q.Value).HasColumnName(columnName).IsRequired();
    }

    public static void ConfigurePercentage<TOwner>(this OwnedNavigationBuilder<TOwner, Percentage> builder, string columnName = "Percentage")
        where TOwner : class
    {
        builder.Property(p => p.Value).HasColumnName(columnName).HasColumnType("decimal(7,4)").IsRequired();
    }
}
EOF

# =========================================================
# Configurations — Order (+ OrderItem)
# =========================================================

cat > "$INFRA_DIR/Persistence/Configurations/OrderConfiguration.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;
using NexusCommerce.Infrastructure.Persistence.Conversions;

namespace NexusCommerce.Infrastructure.Persistence.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");
        builder.HasKey(o => o.Id);

        builder.Property(o => o.Id)
            .HasConversion(new StronglyTypedIdValueConverter<OrderId>(id => id.Value, guid => OrderId.Create(guid).Value))
            .ValueGeneratedNever();

        builder.Property(o => o.CustomerId)
            .HasConversion(new StronglyTypedIdValueConverter<CustomerId>(id => id.Value, guid => CustomerId.Create(guid).Value))
            .IsRequired();

        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(o => o.CreatedAt).IsRequired();
        builder.Property(o => o.ConfirmedAt);
        builder.Property(o => o.Version).IsConcurrencyToken();

        builder.OwnsOne(o => o.Total, b => b.ConfigureMoney());
        builder.OwnsOne(o => o.ShippingAddress, b => b.ConfigureAddress());

        builder.OwnsMany(o => o.Items, itemBuilder =>
        {
            itemBuilder.ToTable("OrderItems");
            itemBuilder.HasKey(i => i.Id);

            itemBuilder.Property(i => i.OrderId)
                .HasConversion(new StronglyTypedIdValueConverter<OrderId>(id => id.Value, guid => OrderId.Create(guid).Value));

            // OrderItem guarda OrderId como propriedade de domínio visível — usamos
            // ela mesma como FK, sem criar uma shadow property redundante.
            itemBuilder.WithOwner().HasForeignKey(i => i.OrderId);

            itemBuilder.Property(i => i.ProductId)
                .HasConversion(new StronglyTypedIdValueConverter<ProductId>(id => id.Value, guid => ProductId.Create(guid).Value));

            itemBuilder.Property(i => i.ProductName).HasMaxLength(200).IsRequired();

            itemBuilder.OwnsOne(i => i.UnitPrice, b => b.ConfigureMoney());
            itemBuilder.OwnsOne(i => i.Quantity, b => b.ConfigureQuantity());
        });

        // Items é uma propriedade computada (get-only) sobre o campo privado
        // _items — sem isso, EF Core tenta usar o "setter" da propriedade, que
        // não existe, e falha ao materializar a coleção.
        builder.Navigation(o => o.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
EOF

# =========================================================
# Configurations — Product (+ Inventory)
# =========================================================

cat > "$INFRA_DIR/Persistence/Configurations/ProductConfiguration.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.ValueObjects;
using NexusCommerce.Infrastructure.Persistence.Conversions;

namespace NexusCommerce.Infrastructure.Persistence.Configurations;

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Id)
            .HasConversion(new StronglyTypedIdValueConverter<ProductId>(id => id.Value, guid => ProductId.Create(guid).Value))
            .ValueGeneratedNever();

        builder.Property(p => p.Name).HasMaxLength(200).IsRequired();
        builder.Property(p => p.IsActive).IsRequired();
        builder.Property(p => p.Version).IsConcurrencyToken();

        builder.OwnsOne(p => p.Price, b => b.ConfigureMoney());

        builder.OwnsOne(p => p.Inventory, inventoryBuilder =>
        {
            inventoryBuilder.HasKey(i => i.Id);

            inventoryBuilder.Property(i => i.ProductId)
                .HasConversion(new StronglyTypedIdValueConverter<ProductId>(id => id.Value, guid => ProductId.Create(guid).Value));

            inventoryBuilder.WithOwner().HasForeignKey(i => i.ProductId);

            inventoryBuilder.Property(i => i.QuantityOnHand).IsRequired();
            inventoryBuilder.Property(i => i.QuantityReserved).IsRequired();
        });
    }
}
EOF

# =========================================================
# Configurations — Customer
# =========================================================

cat > "$INFRA_DIR/Persistence/Configurations/CustomerConfiguration.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.ValueObjects;
using NexusCommerce.Infrastructure.Persistence.Conversions;

namespace NexusCommerce.Infrastructure.Persistence.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Id)
            .HasConversion(new StronglyTypedIdValueConverter<CustomerId>(id => id.Value, guid => CustomerId.Create(guid).Value))
            .ValueGeneratedNever();

        builder.Property(c => c.Name).HasMaxLength(150).IsRequired();
        builder.Property(c => c.RegisteredAt).IsRequired();
        builder.Property(c => c.Version).IsConcurrencyToken();

        // Índice único no banco: reforça (defesa em profundidade) a checagem de
        // e-mail duplicado que já existe em RegisterCustomerCommandHandler.
        builder.OwnsOne(c => c.Email, emailBuilder =>
        {
            emailBuilder.ConfigureEmail();
            emailBuilder.HasIndex(e => e.Value).IsUnique();
        });
    }
}
EOF

# =========================================================
# Configurations — Payment
# =========================================================

cat > "$INFRA_DIR/Persistence/Configurations/PaymentConfiguration.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.ValueObjects;
using NexusCommerce.Infrastructure.Persistence.Conversions;

namespace NexusCommerce.Infrastructure.Persistence.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");
        builder.HasKey(p => p.Id);

        // Payment ainda usa Guid cru como Id (débito técnico já documentado,
        // diferente de todos os outros aggregates) — sem converter aqui.
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.Property(p => p.OrderId)
            .HasConversion(new StronglyTypedIdValueConverter<OrderId>(id => id.Value, guid => OrderId.Create(guid).Value))
            .IsRequired();

        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.TransactionId).HasMaxLength(100);
        builder.Property(p => p.FailureReason).HasMaxLength(500);
        builder.Property(p => p.InitiatedAt).IsRequired();
        builder.Property(p => p.ResolvedAt);
        builder.Property(p => p.Version).IsConcurrencyToken();

        builder.OwnsOne(p => p.Amount, b => b.ConfigureMoney());

        builder.HasIndex(p => p.OrderId);
    }
}
EOF

# =========================================================
# Configurations — Cart (+ CartItem)
# =========================================================

cat > "$INFRA_DIR/Persistence/Configurations/CartConfiguration.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCommerce.Domain.ShoppingCart;
using NexusCommerce.Domain.ValueObjects;
using NexusCommerce.Infrastructure.Persistence.Conversions;

namespace NexusCommerce.Infrastructure.Persistence.Configurations;

public sealed class CartConfiguration : IEntityTypeConfiguration<Cart>
{
    public void Configure(EntityTypeBuilder<Cart> builder)
    {
        builder.ToTable("Carts");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Id)
            .HasConversion(new StronglyTypedIdValueConverter<CartId>(id => id.Value, guid => CartId.Create(guid).Value))
            .ValueGeneratedNever();

        builder.Property(c => c.CustomerId)
            .HasConversion(new StronglyTypedIdValueConverter<CustomerId>(id => id.Value, guid => CustomerId.Create(guid).Value))
            .IsRequired();

        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(c => c.CreatedAt).IsRequired();
        builder.Property(c => c.ExpiresAt).IsRequired();
        builder.Property(c => c.Version).IsConcurrencyToken();

        // Total é calculado em memória (soma dos itens) — nunca persistido.
        builder.Ignore(c => c.Total);

        builder.OwnsMany(c => c.Items, itemBuilder =>
        {
            itemBuilder.ToTable("CartItems");
            itemBuilder.HasKey(i => i.Id);

            // Diferente de OrderItem, CartItem não guarda CartId como propriedade
            // de domínio — assimetria pré-existente no design tático. FK via
            // shadow property, já que não há campo visível para apontar.
            itemBuilder.WithOwner().HasForeignKey("CartId");

            itemBuilder.Property(i => i.ProductId)
                .HasConversion(new StronglyTypedIdValueConverter<ProductId>(id => id.Value, guid => ProductId.Create(guid).Value));

            itemBuilder.Property(i => i.ProductName).HasMaxLength(200).IsRequired();

            itemBuilder.OwnsOne(i => i.UnitPrice, b => b.ConfigureMoney());
            itemBuilder.OwnsOne(i => i.Quantity, b => b.ConfigureQuantity());
        });

        builder.Navigation(c => c.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
EOF

# =========================================================
# Configurations — Promotion
# =========================================================

cat > "$INFRA_DIR/Persistence/Configurations/PromotionConfiguration.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.ValueObjects;
using NexusCommerce.Infrastructure.Persistence.Conversions;

namespace NexusCommerce.Infrastructure.Persistence.Configurations;

public sealed class PromotionConfiguration : IEntityTypeConfiguration<Promotion>
{
    public void Configure(EntityTypeBuilder<Promotion> builder)
    {
        builder.ToTable("Promotions");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Id)
            .HasConversion(new StronglyTypedIdValueConverter<PromotionId>(id => id.Value, guid => PromotionId.Create(guid).Value))
            .ValueGeneratedNever();

        builder.Property(p => p.Code).HasMaxLength(30).IsRequired();
        builder.HasIndex(p => p.Code).IsUnique();

        builder.Property(p => p.Type).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.ValidFrom).IsRequired();
        builder.Property(p => p.ValidUntil).IsRequired();
        builder.Property(p => p.UsageLimit);
        builder.Property(p => p.UsageCount).IsRequired();
        builder.Property(p => p.IsActive).IsRequired();
        builder.Property(p => p.Version).IsConcurrencyToken();

        // Duas propriedades Money? na mesma entidade — nomes de coluna
        // explícitos obrigatórios para não colidir (Amount/Currency duplicados).
        builder.OwnsOne(p => p.PercentageValue, b => b.ConfigurePercentage("PercentageValue"));
        builder.OwnsOne(p => p.FixedAmountValue, b => b.ConfigureMoney("FixedAmountValue_Amount", "FixedAmountValue_Currency"));
        builder.OwnsOne(p => p.MinimumOrderAmount, b => b.ConfigureMoney("MinimumOrderAmount_Amount", "MinimumOrderAmount_Currency"));
    }
}
EOF

# =========================================================
# Configurations — Shipment
# =========================================================

cat > "$INFRA_DIR/Persistence/Configurations/ShipmentConfiguration.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;
using NexusCommerce.Infrastructure.Persistence.Conversions;

namespace NexusCommerce.Infrastructure.Persistence.Configurations;

public sealed class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> builder)
    {
        builder.ToTable("Shipments");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Id)
            .HasConversion(new StronglyTypedIdValueConverter<ShipmentId>(id => id.Value, guid => ShipmentId.Create(guid).Value))
            .ValueGeneratedNever();

        builder.Property(s => s.OrderId)
            .HasConversion(new StronglyTypedIdValueConverter<OrderId>(id => id.Value, guid => OrderId.Create(guid).Value))
            .IsRequired();

        builder.Property(s => s.WeightKg).HasColumnType("decimal(10,3)").IsRequired();
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(s => s.Carrier).HasMaxLength(100);
        builder.Property(s => s.TrackingCode).HasMaxLength(100);
        builder.Property(s => s.FailureReason).HasMaxLength(500);
        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.DispatchedAt);
        builder.Property(s => s.DeliveredAt);
        builder.Property(s => s.Version).IsConcurrencyToken();

        builder.OwnsOne(s => s.DeliveryAddress, b => b.ConfigureAddress());

        // Reforça no banco a regra "1 shipment por pedido" já checada em
        // CreateShipmentCommandHandler.
        builder.HasIndex(s => s.OrderId).IsUnique();
        builder.HasIndex(s => s.TrackingCode);
    }
}
EOF

# =========================================================
# AppDbContext + Factory de design-time (pra gerar migrations sem a API existir)
# =========================================================

cat > "$INFRA_DIR/Persistence/AppDbContext.cs" << 'EOF'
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
EOF

cat > "$INFRA_DIR/Persistence/AppDbContextFactory.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace NexusCommerce.Infrastructure.Persistence;

/// <summary>
/// Usado SOMENTE pela ferramenta `dotnet ef` em tempo de design (migrations
/// add/remove). Existe porque a API (composition root real) ainda não tem
/// AddDbContext configurado — sem isso, `dotnet ef migrations add` não teria
/// como descobrir o AppDbContext. Nunca é chamado em runtime pela aplicação.
/// </summary>
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();

        var connectionString = Environment.GetEnvironmentVariable("NEXUSCOMMERCE_DESIGN_TIME_CONNECTION")
            ?? "Host=localhost;Database=nexuscommerce;Username=postgres;Password=postgres";

        optionsBuilder.UseNpgsql(connectionString);

        return new AppDbContext(optionsBuilder.Options);
    }
}
EOF

# =========================================================
# EfUnitOfWork
# =========================================================

cat > "$INFRA_DIR/Persistence/EfUnitOfWork.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using NexusCommerce.Application.Common;

namespace NexusCommerce.Infrastructure.Persistence;

/// <summary>
/// CommitAsync retorna false em conflito de concorrência otimista (Version
/// desatualizado — ver AggregateRoot.Version). ATENÇÃO: nenhum dos ~20
/// Command Handlers já escritos checa esse retorno hoje (todos fazem só
/// `await unitOfWork.CommitAsync(...)` e ignoram o bool). Essa é a peça que
/// falta pra fechar o Débito #3 de vez — não mexi nos handlers agora porque
/// isso toca TODOS eles de uma vez; fica como próximo passo explícito.
/// </summary>
public sealed class EfUnitOfWork(AppDbContext dbContext) : IUnitOfWork
{
    public async Task<bool> CommitAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
EOF

# =========================================================
# Repositórios EF Core
# =========================================================

cat > "$INFRA_DIR/Persistence/Repositories/EfOrderRepository.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Repositories;

/// <summary>
/// GetByIdAsync e GetWithItemsAsync fazem a MESMA query: Items é owned type
/// (OwnsMany), sempre carregado junto com o Order pelo EF Core — não existe
/// "Order sem Items" nesta modelagem. A distinção na interface do Domain
/// antecipava uma estratégia de lazy loading que não está em uso.
/// </summary>
public sealed class EfOrderRepository(AppDbContext dbContext) : IOrderRepository
{
    public async Task<Order?> GetByIdAsync(OrderId id, CancellationToken cancellationToken = default) =>
        await dbContext.Orders.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public async Task<Order?> GetWithItemsAsync(OrderId id, CancellationToken cancellationToken = default) =>
        await dbContext.Orders.FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Order>> GetByCustomerAsync(CustomerId customerId, CancellationToken cancellationToken = default) =>
        await dbContext.Orders.Where(o => o.CustomerId == customerId).ToListAsync(cancellationToken);

    public async Task AddAsync(Order aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Orders.AddAsync(aggregate, cancellationToken);

    public void Update(Order aggregate) => dbContext.Orders.Update(aggregate);

    public void Remove(Order aggregate) => dbContext.Orders.Remove(aggregate);
}
EOF

cat > "$INFRA_DIR/Persistence/Repositories/EfProductRepository.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Repositories;

public sealed class EfProductRepository(AppDbContext dbContext) : IProductRepository
{
    public async Task<Product?> GetByIdAsync(ProductId id, CancellationToken cancellationToken = default) =>
        await dbContext.Products.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Product>> GetByIdsAsync(IEnumerable<ProductId> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();
        return await dbContext.Products.Where(p => idList.Contains(p.Id)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Product>> GetActiveAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Products.Where(p => p.IsActive).ToListAsync(cancellationToken);

    public async Task AddAsync(Product aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Products.AddAsync(aggregate, cancellationToken);

    public void Update(Product aggregate) => dbContext.Products.Update(aggregate);

    public void Remove(Product aggregate) => dbContext.Products.Remove(aggregate);
}
EOF

cat > "$INFRA_DIR/Persistence/Repositories/EfCustomerRepository.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Repositories;

public sealed class EfCustomerRepository(AppDbContext dbContext) : ICustomerRepository
{
    public async Task<Customer?> GetByIdAsync(CustomerId id, CancellationToken cancellationToken = default) =>
        await dbContext.Customers.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    // Email é owned type (navegação), não coluna escalar convertida — por isso
    // a comparação precisa ser feita pelo .Value (traduzível pra SQL), nunca
    // comparando o objeto Email inteiro diretamente.
    public async Task<Customer?> GetByEmailAsync(Email email, CancellationToken cancellationToken = default) =>
        await dbContext.Customers.FirstOrDefaultAsync(c => c.Email.Value == email.Value, cancellationToken);

    public async Task<bool> ExistsAsync(CustomerId id, CancellationToken cancellationToken = default) =>
        await dbContext.Customers.AnyAsync(c => c.Id == id, cancellationToken);

    public async Task AddAsync(Customer aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Customers.AddAsync(aggregate, cancellationToken);

    public void Update(Customer aggregate) => dbContext.Customers.Update(aggregate);

    public void Remove(Customer aggregate) => dbContext.Customers.Remove(aggregate);
}
EOF

cat > "$INFRA_DIR/Persistence/Repositories/EfPaymentRepository.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Repositories;

public sealed class EfPaymentRepository(AppDbContext dbContext) : IPaymentRepository
{
    public async Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Payments.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<Payment?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken = default) =>
        await dbContext.Payments.FirstOrDefaultAsync(p => p.OrderId == orderId, cancellationToken);

    public async Task AddAsync(Payment aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Payments.AddAsync(aggregate, cancellationToken);

    public void Update(Payment aggregate) => dbContext.Payments.Update(aggregate);

    public void Remove(Payment aggregate) => dbContext.Payments.Remove(aggregate);
}
EOF

cat > "$INFRA_DIR/Persistence/Repositories/EfCartRepository.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.ShoppingCart;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Repositories;

public sealed class EfCartRepository(AppDbContext dbContext) : ICartRepository
{
    public async Task<Cart?> GetByIdAsync(CartId id, CancellationToken cancellationToken = default) =>
        await dbContext.Carts.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<Cart?> GetActiveByCustomerAsync(CustomerId customerId, CancellationToken cancellationToken = default) =>
        await dbContext.Carts.FirstOrDefaultAsync(
            c => c.CustomerId == customerId && c.Status == CartStatus.Active,
            cancellationToken);

    public async Task<IReadOnlyList<Cart>> GetExpiredAsync(DateTime asOf, CancellationToken cancellationToken = default) =>
        await dbContext.Carts.Where(c => c.ExpiresAt <= asOf).ToListAsync(cancellationToken);

    public async Task AddAsync(Cart aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Carts.AddAsync(aggregate, cancellationToken);

    public void Update(Cart aggregate) => dbContext.Carts.Update(aggregate);

    public void Remove(Cart aggregate) => dbContext.Carts.Remove(aggregate);
}
EOF

cat > "$INFRA_DIR/Persistence/Repositories/EfPromotionRepository.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Repositories;

public sealed class EfPromotionRepository(AppDbContext dbContext) : IPromotionRepository
{
    public async Task<Promotion?> GetByIdAsync(PromotionId id, CancellationToken cancellationToken = default) =>
        await dbContext.Promotions.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<Promotion?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var normalizedCode = code.Trim().ToUpperInvariant();
        return await dbContext.Promotions.FirstOrDefaultAsync(p => p.Code == normalizedCode, cancellationToken);
    }

    public async Task AddAsync(Promotion aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Promotions.AddAsync(aggregate, cancellationToken);

    public void Update(Promotion aggregate) => dbContext.Promotions.Update(aggregate);

    public void Remove(Promotion aggregate) => dbContext.Promotions.Remove(aggregate);
}
EOF

cat > "$INFRA_DIR/Persistence/Repositories/EfShipmentRepository.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Shipping;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Repositories;

public sealed class EfShipmentRepository(AppDbContext dbContext) : IShipmentRepository
{
    public async Task<Shipment?> GetByIdAsync(ShipmentId id, CancellationToken cancellationToken = default) =>
        await dbContext.Shipments.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task<Shipment?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken = default) =>
        await dbContext.Shipments.FirstOrDefaultAsync(s => s.OrderId == orderId, cancellationToken);

    public async Task<Shipment?> GetByTrackingCodeAsync(string trackingCode, CancellationToken cancellationToken = default) =>
        await dbContext.Shipments.FirstOrDefaultAsync(s => s.TrackingCode == trackingCode, cancellationToken);

    public async Task AddAsync(Shipment aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Shipments.AddAsync(aggregate, cancellationToken);

    public void Update(Shipment aggregate) => dbContext.Shipments.Update(aggregate);

    public void Remove(Shipment aggregate) => dbContext.Shipments.Remove(aggregate);
}
EOF

# =========================================================
# IEventPublisher — placeholder (log), não é a integração SNS real
# =========================================================

cat > "$INFRA_DIR/Messaging/LoggingEventPublisher.cs" << 'EOF'
using System.Text.Json;
using Microsoft.Extensions.Logging;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Infrastructure.Messaging;

/// <summary>
/// Implementação PLACEHOLDER de IEventPublisher — só loga os eventos como
/// JSON, não publica de verdade em lugar nenhum. Satisfaz a interface para
/// o sistema funcionar fim-a-fim sem exigir credenciais AWS reais para
/// rodar localmente.
///
/// NÃO é a implementação de produção. A stack documentada usa AWS SNS/SQS,
/// mas a integração real (AWSSDK.SimpleNotificationService, ARNs de tópico,
/// serialização versionada do Published Language) ainda não foi construída
/// — não há ambiente AWS disponível pra validar contra ele nesta rodada.
/// </summary>
public sealed class LoggingEventPublisher(ILogger<LoggingEventPublisher> logger) : IEventPublisher
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = false };

    public Task PublishAsync(IReadOnlyList<IDomainEvent> domainEvents, CancellationToken cancellationToken = default)
    {
        foreach (var domainEvent in domainEvents)
        {
            var payload = JsonSerializer.Serialize(domainEvent, domainEvent.GetType(), SerializerOptions);
            logger.LogInformation(
                "[IntegrationEvent] {EventType} ({EventId}): {Payload}",
                domainEvent.GetType().Name,
                domainEvent.EventId,
                payload);
        }

        return Task.CompletedTask;
    }
}
EOF

# =========================================================
# Composition root da Infrastructure
# =========================================================

cat > "$INFRA_DIR/DependencyInjection.cs" << 'EOF'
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
EOF

dotnet build "$DOMAIN_PROJ"
dotnet build "$APP_PROJ"
dotnet build "$INFRA_PROJ"

echo ""
echo ">>> Build da Infrastructure OK. Para gerar as migrations (não executado aqui):"
echo ">>>   dotnet tool install --global dotnet-ef   (se ainda não tiver)"
echo ">>>   dotnet ef migrations add InitialCreate --project $INFRA_PROJ -o Persistence/Migrations"
echo ">>>   dotnet ef database update --project $INFRA_PROJ   (exige Postgres real rodando)"