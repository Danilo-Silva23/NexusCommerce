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
