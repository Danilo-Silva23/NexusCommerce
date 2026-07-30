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
