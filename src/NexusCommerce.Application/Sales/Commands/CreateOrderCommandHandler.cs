using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Sales.Commands;

public sealed class CreateOrderCommandHandler(
    IOrderRepository orderRepository,
    ICustomerRepository customerRepository,
    IProductRepository productRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<CreateOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        var customerIdResult = CustomerId.Create(request.CustomerId);
        if (customerIdResult.IsFailure)
            return Result.Failure<Guid>(customerIdResult.Error);

        var customerExists = await customerRepository.ExistsAsync(customerIdResult.Value, cancellationToken);
        if (!customerExists)
            return Result.Failure<Guid>("Customer not found.", ErrorType.NotFound);

        if (request.Items.Count == 0)
            return Result.Failure<Guid>("Order must contain at least one item.");

        var productIdResults = request.Items
            .Select(item => ProductId.Create(item.ProductId))
            .ToList();

        var invalidProductId = productIdResults.FirstOrDefault(r => r.IsFailure);
        if (invalidProductId is not null)
            return Result.Failure<Guid>(invalidProductId.Error);

        var productIds = productIdResults.Select(r => r.Value).ToList();
        var products = await productRepository.GetByIdsAsync(productIds, cancellationToken);

        var order = Order.Create(customerIdResult.Value, request.ShippingAddress);

        foreach (var itemRequest in request.Items)
        {
            var productId = ProductId.Create(itemRequest.ProductId).Value;
            var product = products.FirstOrDefault(p => p.Id == productId);

            if (product is null)
                return Result.Failure<Guid>($"Product {itemRequest.ProductId} not found.", ErrorType.NotFound);

            if (!product.IsActive)
                return Result.Failure<Guid>($"Product {itemRequest.ProductId} is not available for purchase.");

            var quantityResult = Quantity.Create(itemRequest.Quantity);
            if (quantityResult.IsFailure)
                return Result.Failure<Guid>(quantityResult.Error);

            if (quantityResult.Value.Value > product.Inventory.AvailableQuantity)
                return Result.Failure<Guid>($"Product {itemRequest.ProductId} has insufficient stock.");

            var addItemResult = order.AddItem(productId, product.Name, product.Price, quantityResult.Value);
            if (addItemResult.IsFailure)
                return Result.Failure<Guid>(addItemResult.Error);
        }

        await orderRepository.AddAsync(order, cancellationToken);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return Result.Failure<Guid>(commitResult.Error, commitResult.ErrorType);

        await eventPublisher.PublishAsync(order.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(order.DomainEvents, cancellationToken);
        order.ClearDomainEvents();

        return Result.Success(order.Id.Value);
    }
}
