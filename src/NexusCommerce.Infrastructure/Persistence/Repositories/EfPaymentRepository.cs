using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Repositories;

public sealed class EfPaymentRepository(AppDbContext dbContext) : IPaymentRepository
{
    public async Task<Payment?> GetByIdAsync(PaymentId id, CancellationToken cancellationToken = default) =>
        await dbContext.Payments.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<Payment?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken = default) =>
        await dbContext.Payments.FirstOrDefaultAsync(p => p.OrderId == orderId, cancellationToken);

    public async Task AddAsync(Payment aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Payments.AddAsync(aggregate, cancellationToken);

    public void Update(Payment aggregate) => dbContext.Payments.Update(aggregate);

    public void Remove(Payment aggregate) => dbContext.Payments.Remove(aggregate);
}
