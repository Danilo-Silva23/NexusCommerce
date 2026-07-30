#!/bin/bash
set -e

INFRA_PROJ=$(find . -iname "NexusCommerce.Infrastructure.csproj" | head -n 1)
if [ -z "$INFRA_PROJ" ]; then
  echo "Infrastructure não encontrada. Rode a partir da raiz da solution."
  exit 1
fi
INFRA_DIR=$(dirname "$INFRA_PROJ")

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

        // FIX: Inventory é OwnsOne SEM ToTable — vive inline na tabela Products
        // (mesma linha, colunas próprias). Não precisa (e não pode ter) chave
        // própria nem FK: isso é coisa de tabela SEPARADA (como OrderItem/CartItem,
        // que usam OwnsMany + ToTable). Id e ProductId de Inventory são detalhe
        // interno do Domain (Entity<Guid> base + referência ao dono) — não têm
        // razão de existir como coluna, então são ignorados aqui.
        builder.OwnsOne(p => p.Inventory, inventoryBuilder =>
        {
            inventoryBuilder.Property(i => i.QuantityOnHand).HasColumnName("QuantityOnHand").IsRequired();
            inventoryBuilder.Property(i => i.QuantityReserved).HasColumnName("QuantityReserved").IsRequired();

            inventoryBuilder.Ignore(i => i.Id);
            inventoryBuilder.Ignore(i => i.ProductId);
        });

        builder.Navigation(p => p.Inventory).IsRequired();
    }
}
EOF

dotnet build "$INFRA_PROJ"