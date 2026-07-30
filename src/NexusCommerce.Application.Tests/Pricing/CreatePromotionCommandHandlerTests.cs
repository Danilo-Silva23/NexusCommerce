using FluentAssertions;
using NexusCommerce.Application.Pricing.Commands;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Application.Tests.Pricing;

public class CreatePercentageDiscountPromotionCommandHandlerTests
{
    private static readonly DateTime ValidFrom = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ValidUntil = new(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Handle_WithValidData_ShouldCreateAndPublishEvent()
    {
        var promotionRepo = new FakePromotionRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new CreatePercentageDiscountPromotionCommandHandler(promotionRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(
            new CreatePercentageDiscountPromotionCommand("BLACKFRIDAY", 15m, ValidFrom, ValidUntil, null, null, null),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        eventPublisher.PublishedEvents.Should().Contain(e => e is PromotionCreatedEvent);
    }

    [Fact]
    public async Task Handle_WithDuplicateCode_ShouldReturnFailure()
    {
        var promotionRepo = new FakePromotionRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var existing = Promotion.CreatePercentageDiscount("TEN", Percentage.Create(10m).Value, ValidFrom, ValidUntil).Value;
        promotionRepo.Seed(existing);

        var handler = new CreatePercentageDiscountPromotionCommandHandler(promotionRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(
            new CreatePercentageDiscountPromotionCommand("TEN", 20m, ValidFrom, ValidUntil, null, null, null),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Promotion code 'TEN' already exists.");
    }

    [Fact]
    public async Task Handle_WithInvalidPercentage_ShouldReturnFailure()
    {
        var promotionRepo = new FakePromotionRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new CreatePercentageDiscountPromotionCommandHandler(promotionRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(
            new CreatePercentageDiscountPromotionCommand("OVER", 150m, ValidFrom, ValidUntil, null, null, null),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WithMinimumOrderAmount_ShouldSucceed()
    {
        var promotionRepo = new FakePromotionRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new CreatePercentageDiscountPromotionCommandHandler(promotionRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(
            new CreatePercentageDiscountPromotionCommand("MIN100", 10m, ValidFrom, ValidUntil, 100m, "BRL", null),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }
}

public class CreateFixedAmountDiscountPromotionCommandHandlerTests
{
    private static readonly DateTime ValidFrom = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ValidUntil = new(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Handle_WithValidData_ShouldSucceed()
    {
        var promotionRepo = new FakePromotionRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new CreateFixedAmountDiscountPromotionCommandHandler(promotionRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(
            new CreateFixedAmountDiscountPromotionCommand("WELCOME20", 20m, "BRL", ValidFrom, ValidUntil, null, null),
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WithDuplicateCode_ShouldReturnFailure()
    {
        var promotionRepo = new FakePromotionRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var existing = Promotion.CreateFixedAmountDiscount("WELCOME20", MoneyFactory.Create(20m).Value, ValidFrom, ValidUntil).Value;
        promotionRepo.Seed(existing);

        var handler = new CreateFixedAmountDiscountPromotionCommandHandler(promotionRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(
            new CreateFixedAmountDiscountPromotionCommand("WELCOME20", 30m, "BRL", ValidFrom, ValidUntil, null, null),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Promotion code 'WELCOME20' already exists.");
    }

    [Fact]
    public async Task Handle_WithZeroAmount_ShouldReturnFailure()
    {
        var promotionRepo = new FakePromotionRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new CreateFixedAmountDiscountPromotionCommandHandler(promotionRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(
            new CreateFixedAmountDiscountPromotionCommand("ZERO", 0m, "BRL", ValidFrom, ValidUntil, null, null),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Fixed discount amount must be greater than zero.");
    }
}
