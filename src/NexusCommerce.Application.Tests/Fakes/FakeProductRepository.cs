using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Tests.Fakes;

internal sealed class FakeProductRepository : IProductRepository
{
    private readonly Dictionary<ProductId, Product> _products = new();

    public void Seed(Product product) => _products[product.Id] = product;

    public Task<Product?> GetByIdAsync(ProductId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_products.GetValueOrDefault(id));

    public Task<IReadOnlyList<Product>> GetByIdsAsync(IEnumerable<ProductId> ids, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Product>>(ids.Where(_products.ContainsKey).Select(id => _products[id]).ToList());

    public Task<IReadOnlyList<Product>> GetActiveAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Product>>(_products.Values.Where(p => p.IsActive).ToList());

    public Task AddAsync(Product aggregate, CancellationToken cancellationToken = default)
    {
        _products[aggregate.Id] = aggregate;
        return Task.CompletedTask;
    }

    public void Update(Product aggregate) => _products[aggregate.Id] = aggregate;

    public void Remove(Product aggregate) => _products.Remove(aggregate.Id);
}
