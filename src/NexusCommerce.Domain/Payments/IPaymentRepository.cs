using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Payments;

public interface IPaymentRepository : IRepository<Payment, Guid>
{
    Task<Payment?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken = default);
}
