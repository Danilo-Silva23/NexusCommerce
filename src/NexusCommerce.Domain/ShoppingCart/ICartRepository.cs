using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.ShoppingCart;

public interface ICartRepository : IRepository<Cart, CartId>
{
    /// <summary>Regra de negócio: um Customer tem no máximo um carrinho Active por vez.</summary>
    Task<Cart?> GetActiveByCustomerAsync(CustomerId customerId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Cart>> GetExpiredAsync(DateTime asOf, CancellationToken cancellationToken = default);
}
