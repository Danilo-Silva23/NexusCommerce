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
