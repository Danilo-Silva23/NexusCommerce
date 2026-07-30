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
