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
