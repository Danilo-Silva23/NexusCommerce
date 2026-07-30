using MediatR;
using NexusCommerce.Application.Sales.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Sales.Queries;

public sealed class GetOrderByIdQueryHandler(IOrderRepository orderRepository)
    : IRequestHandler<GetOrderByIdQuery, Result<OrderDto>>
{
    public async Task<Result<OrderDto>> Handle(GetOrderByIdQuery request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure<OrderDto>(orderIdResult.Error);

        var order = await orderRepository.GetWithItemsAsync(orderIdResult.Value, cancellationToken);
        if (order is null)
            return Result.Failure<OrderDto>("Order not found.", ErrorType.NotFound);

        var itemDtos = order.Items
            .Select(item => new OrderItemDto(
                item.ProductId.Value,
                item.ProductName,
                item.UnitPrice.Amount,
                item.UnitPrice.Currency,
                item.Quantity.Value,
                item.Subtotal.Amount))
            .ToList();

        var dto = new OrderDto(
            order.Id.Value,
            order.CustomerId.Value,
            order.Status.ToString(),
            order.Total.Amount,
            order.Total.Currency,
            order.CreatedAt,
            order.ConfirmedAt,
            itemDtos);

        return Result.Success(dto);
    }
}
