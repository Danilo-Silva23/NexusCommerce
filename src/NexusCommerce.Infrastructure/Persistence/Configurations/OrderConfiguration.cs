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
