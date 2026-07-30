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
