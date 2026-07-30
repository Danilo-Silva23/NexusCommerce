using FluentAssertions;
using NexusCommerce.Application.Pricing.Queries;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Application.Tests.Pricing;

public class GetPromotionByCodeQueryHandlerTests
{
    private static readonly DateTime ValidFrom = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ValidUntil = new(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Handle_WhenExists_ShouldReturnDto()
    {
        var promotionRepo = new FakePromotionRepository();
        var promotion = Promotion.CreatePercentageDiscount("TEN", Percentage.Create(10m).Value, ValidFrom, ValidUntil).Value;
        promotionRepo.Seed(promotion);

        var handler = new GetPromotionByCodeQueryHandler(promotionRepo);
        var result = await handler.Handle(new GetPromotionByCodeQuery("TEN"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Code.Should().Be("TEN");
    }

    [Fact]
    public async Task Handle_WhenNotFound_ShouldReturnFailure()
    {
        var promotionRepo = new FakePromotionRepository();

        var handler = new GetPromotionByCodeQueryHandler(promotionRepo);
        var result = await handler.Handle(new GetPromotionByCodeQuery("INEXISTENTE"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Promotion not found.");
    }
}
