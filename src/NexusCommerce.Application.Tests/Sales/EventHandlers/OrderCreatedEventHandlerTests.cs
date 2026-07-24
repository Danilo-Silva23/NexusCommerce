using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NexusCommerce.Application.Sales.EventHandlers;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Application.Tests.Sales.EventHandlers;

public class OrderCreatedEventHandlerTests
{
    private static Address ValidAddress() =>
        Address.Create("Rua Augusta", "100", "Consolação", "São Paulo", "SP", "01305000").Value;

    private static OrderCreatedEventHandler CreateHandler(
        FakeOrderRepository orderRepo,
        FakeProductRepository productRepo,
        FakeUnitOfWork unitOfWork,
        FakeEventPublisher eventPublisher,
        FakeDomainEventDispatcher dispatcher) =>
        new(orderRepo, productRepo, unitOfWork, eventPublisher, dispatcher, NullLogger<OrderCreatedEventHandler>.Instance);

    [Fact]
    public async Task HandleAsync_WhenAllItemsReserveSuccessfully_ShouldNotCancelOrder()
    {
        var orderRepo = new FakeOrderRepository();
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var productA = Product.Create("Item A", MoneyFactory.Create(50m).Value, 10).Value;
        var productB = Product.Create("Item B", MoneyFactory.Create(30m).Value, 10).Value;
        productRepo.Seed(productA);
        productRepo.Seed(productB);

        var order = Order.Create(CustomerId.New(), ValidAddress());
        order.AddItem(productA.Id, productA.Name, productA.Price, Quantity.Create(2).Value);
        order.AddItem(productB.Id, productB.Name, productB.Price, Quantity.Create(1).Value);
        await orderRepo.AddAsync(order);

        var handler = CreateHandler(orderRepo, productRepo, unitOfWork, eventPublisher, dispatcher);
        var domainEvent = new OrderCreatedEvent(order.Id, order.CustomerId, order.Total);

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        order.Status.Should().Be(OrderStatus.Pending);
        productA.Inventory.QuantityReserved.Should().Be(2);
        productB.Inventory.QuantityReserved.Should().Be(1);
        unitOfWork.CommitCount.Should().Be(2);
        eventPublisher.PublishedEvents.Should().Contain(e => e is ProductStockReservedEvent);
        eventPublisher.PublishedEvents.Should().NotContain(e => e is OrderCancelledEvent);
    }

    [Fact]
    public async Task HandleAsync_WhenOneOfTwoItemsFailsReservation_ShouldReleaseSuccessfulReservationAndCancelOrder()
    {
        var orderRepo = new FakeOrderRepository();
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var productA = Product.Create("Item A", MoneyFactory.Create(50m).Value, 10).Value; // estoque suficiente
        var productB = Product.Create("Item B", MoneyFactory.Create(30m).Value, 0).Value;  // sem estoque
        productRepo.Seed(productA);
        productRepo.Seed(productB);

        var order = Order.Create(CustomerId.New(), ValidAddress());
        order.AddItem(productA.Id, productA.Name, productA.Price, Quantity.Create(2).Value);
        order.AddItem(productB.Id, productB.Name, productB.Price, Quantity.Create(1).Value);
        await orderRepo.AddAsync(order);

        var handler = CreateHandler(orderRepo, productRepo, unitOfWork, eventPublisher, dispatcher);
        var domainEvent = new OrderCreatedEvent(order.Id, order.CustomerId, order.Total);

        await handler.HandleAsync(domainEvent, CancellationToken.None);

        // Compensação: a reserva de productA foi revertida.
        productA.Inventory.QuantityReserved.Should().Be(0);
        productA.Inventory.AvailableQuantity.Should().Be(10);

        // O pedido inteiro é cancelado, não só o item que faltou estoque.
        order.Status.Should().Be(OrderStatus.Cancelled);

        eventPublisher.PublishedEvents.Should().Contain(e => e is ProductStockReservedEvent);
        eventPublisher.PublishedEvents.Should().Contain(e => e is ProductStockReleasedEvent);
        eventPublisher.PublishedEvents.Should().Contain(e => e is OrderCancelledEvent);

        dispatcher.DispatchedEvents.Should().Contain(e => e is OrderCancelledEvent);

        // 1 commit (reserva productA) + 1 commit (release productA) + 1 commit (cancel order) = 3.
        unitOfWork.CommitCount.Should().Be(3);
    }

    [Fact]
    public async Task HandleAsync_WhenOrderNotFound_ShouldThrow()
    {
        var orderRepo = new FakeOrderRepository();
        var productRepo = new FakeProductRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = CreateHandler(orderRepo, productRepo, unitOfWork, eventPublisher, dispatcher);
        var domainEvent = new OrderCreatedEvent(OrderId.New(), CustomerId.New(), MoneyFactory.Zero());

        Func<Task> act = () => handler.HandleAsync(domainEvent, CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }
}
