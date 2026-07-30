using FluentAssertions;
using NexusCommerce.Application.Pricing.Commands;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Application.Tests.Pricing;

public class ActivatePromotionCommandHandlerTests
{
    private static readonly DateTime ValidFrom = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ValidUntil = new(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Handle_WhenInactive_ShouldActivate()
    {
        var promotionRepo = new FakePromotionRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var promotion = Promotion.CreatePercentageDiscount("TEN", Percentage.Create(10m).Value, ValidFrom, ValidUntil).Value;
        promotion.Deactivate();
        promotionRepo.Seed(promotion);

        var handler = new ActivatePromotionCommandHandler(promotionRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ActivatePromotionCommand(promotion.Id.Value), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        promotion.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WhenAlreadyActive_ShouldReturnFailure()
    {
        var promotionRepo = new FakePromotionRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var promotion = Promotion.CreatePercentageDiscount("TEN", Percentage.Create(10m).Value, ValidFrom, ValidUntil).Value;
        promotionRepo.Seed(promotion);

        var handler = new ActivatePromotionCommandHandler(promotionRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ActivatePromotionCommand(promotion.Id.Value), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Promotion is already active.");
    }

    [Fact]
    public async Task Handle_WhenNotFound_ShouldReturnFailure()
    {
        var promotionRepo = new FakePromotionRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new ActivatePromotionCommandHandler(promotionRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ActivatePromotionCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Promotion not found.");
    }

    [Fact]
    public async Task Handle_WithEmptyGuid_ShouldReturnFailureInsteadOfThrowing()
    {
        var promotionRepo = new FakePromotionRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new ActivatePromotionCommandHandler(promotionRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ActivatePromotionCommand(Guid.Empty), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("PromotionId cannot be empty.");
    }
}

public class DeactivatePromotionCommandHandlerTests
{
    private static readonly DateTime ValidFrom = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ValidUntil = new(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Handle_WhenActive_ShouldDeactivate()
    {
        var promotionRepo = new FakePromotionRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var promotion = Promotion.CreatePercentageDiscount("TEN", Percentage.Create(10m).Value, ValidFrom, ValidUntil).Value;
        promotionRepo.Seed(promotion);

        var handler = new DeactivatePromotionCommandHandler(promotionRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new DeactivatePromotionCommand(promotion.Id.Value), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        promotion.IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_WhenAlreadyInactive_ShouldReturnFailure()
    {
        var promotionRepo = new FakePromotionRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var promotion = Promotion.CreatePercentageDiscount("TEN", Percentage.Create(10m).Value, ValidFrom, ValidUntil).Value;
        promotion.Deactivate();
        promotionRepo.Seed(promotion);

        var handler = new DeactivatePromotionCommandHandler(promotionRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new DeactivatePromotionCommand(promotion.Id.Value), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Promotion is already inactive.");
    }

    [Fact]
    public async Task Handle_WhenNotFound_ShouldReturnFailure()
    {
        var promotionRepo = new FakePromotionRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new DeactivatePromotionCommandHandler(promotionRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new DeactivatePromotionCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Promotion not found.");
    }
}
