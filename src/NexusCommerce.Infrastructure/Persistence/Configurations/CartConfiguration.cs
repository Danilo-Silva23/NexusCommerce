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
