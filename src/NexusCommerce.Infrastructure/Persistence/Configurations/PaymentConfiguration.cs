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

        // CORREÇÃO: Payment.Id agora é PaymentId (tipado), mesmo padrão dos
        // outros 6 aggregates. A coluna no banco continua uuid — só ganhou
        // o converter do lado C#, não deveria gerar diff de schema real.
        builder.Property(p => p.Id)
            .HasConversion(new StronglyTypedIdValueConverter<PaymentId>(id => id.Value, guid => PaymentId.Create(guid).Value))
            .ValueGeneratedNever();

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
