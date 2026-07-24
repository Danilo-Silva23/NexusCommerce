using FluentAssertions;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Pricing;
using NexusCommerce.Domain.Tests.Common;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Domain.Tests.Pricing;

public class PromotionTests
{
    private static readonly DateTime ValidFrom = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ValidUntil = new(2026, 12, 31, 23, 59, 59, DateTimeKind.Utc);
    private static readonly DateTime WithinRange = new(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void CreatePercentageDiscount_WithValidData_ShouldSucceedAndRaiseEvent()
    {
        var percentage = Percentage.Create(15m).Value;

        var result = Promotion.CreatePercentageDiscount("BLACKFRIDAY", percentage, ValidFrom, ValidUntil);

        result.IsSuccess.Should().BeTrue();
        result.Value.Code.Should().Be("BLACKFRIDAY");
        result.Value.IsActive.Should().BeTrue();
        result.Value.DomainEvents.Should().ContainSingle(e => e is PromotionCreatedEvent);
    }

    [Fact]
    public void CreatePercentageDiscount_ShouldNormalizeCodeToUpperCase()
    {
        var percentage = Percentage.Create(10m).Value;

        var result = Promotion.CreatePercentageDiscount("  black10  ", percentage, ValidFrom, ValidUntil);

        result.Value.Code.Should().Be("BLACK10");
    }

    [Fact]
    public void CreateFixedAmountDiscount_WithValidData_ShouldSucceed()
    {
        var fixedAmount = TestBuilders.ValidMoney(20m);

        var result = Promotion.CreateFixedAmountDiscount("WELCOME20", fixedAmount, ValidFrom, ValidUntil);

        result.IsSuccess.Should().BeTrue();
        result.Value.FixedAmountValue.Should().Be(fixedAmount);
    }

    [Fact]
    public void CreateFixedAmountDiscount_WithZeroAmount_ShouldReturnFailure()
    {
        var zero = MoneyFactory.Zero();

        var result = Promotion.CreateFixedAmountDiscount("WELCOME0", zero, ValidFrom, ValidUntil);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Fixed discount amount must be greater than zero.");
    }

    [Fact]
    public void Create_WithValidUntilBeforeValidFrom_ShouldReturnFailure()
    {
        var percentage = Percentage.Create(10m).Value;

        var result = Promotion.CreatePercentageDiscount("INVALID", percentage, ValidUntil, ValidFrom);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("ValidUntil must be after ValidFrom.");
    }

    [Theory]
    [InlineData("")]
    [InlineData("AB")]
    public void Create_WithInvalidCode_ShouldReturnFailure(string invalidCode)
    {
        var percentage = Percentage.Create(10m).Value;

        var result = Promotion.CreatePercentageDiscount(invalidCode, percentage, ValidFrom, ValidUntil);

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void ApplyDiscount_PercentageWithinValidity_ShouldReduceTotal()
    {
        var percentage = Percentage.Create(10m).Value;
        var promotion = Promotion.CreatePercentageDiscount("TEN", percentage, ValidFrom, ValidUntil).Value;
        var orderTotal = TestBuilders.ValidMoney(100m);

        var result = promotion.ApplyDiscount(orderTotal, WithinRange);

        result.IsSuccess.Should().BeTrue();
        result.Value.Amount.Should().Be(90m);
    }

    [Fact]
    public void ApplyDiscount_FixedAmountGreaterThanTotal_ShouldCapAtZero()
    {
        var fixedAmount = TestBuilders.ValidMoney(200m);
        var promotion = Promotion.CreateFixedAmountDiscount("BIG200", fixedAmount, ValidFrom, ValidUntil).Value;
        var orderTotal = TestBuilders.ValidMoney(100m);

        var result = promotion.ApplyDiscount(orderTotal, WithinRange);

        result.IsSuccess.Should().BeTrue();
        result.Value.Amount.Should().Be(0m);
    }

    [Fact]
    public void ApplyDiscount_OutsideValidityWindow_ShouldReturnFailure()
    {
        var percentage = Percentage.Create(10m).Value;
        var promotion = Promotion.CreatePercentageDiscount("TEN", percentage, ValidFrom, ValidUntil).Value;
        var orderTotal = TestBuilders.ValidMoney(100m);

        var result = promotion.ApplyDiscount(orderTotal, ValidUntil.AddDays(1));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Promotion is not valid or has expired at the given moment.");
    }

    [Fact]
    public void ApplyDiscount_BelowMinimumOrderAmount_ShouldReturnFailure()
    {
        var percentage = Percentage.Create(10m).Value;
        var minimumAmount = TestBuilders.ValidMoney(500m);
        var promotion = Promotion.CreatePercentageDiscount("TEN", percentage, ValidFrom, ValidUntil, minimumAmount).Value;
        var orderTotal = TestBuilders.ValidMoney(100m);

        var result = promotion.ApplyDiscount(orderTotal, WithinRange);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Order total does not meet the minimum amount required for this promotion.");
    }

    [Fact]
    public void ApplyDiscount_WhenInactive_ShouldReturnFailure()
    {
        var percentage = Percentage.Create(10m).Value;
        var promotion = Promotion.CreatePercentageDiscount("TEN", percentage, ValidFrom, ValidUntil).Value;
        promotion.Deactivate();

        var result = promotion.ApplyDiscount(TestBuilders.ValidMoney(100m), WithinRange);

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void RegisterUsage_UnderLimit_ShouldSucceedAndRaiseEvent()
    {
        var percentage = Percentage.Create(10m).Value;
        var promotion = Promotion.CreatePercentageDiscount("LIMITED", percentage, ValidFrom, ValidUntil, usageLimit: 2).Value;

        var result = promotion.RegisterUsage();

        result.IsSuccess.Should().BeTrue();
        promotion.UsageCount.Should().Be(1);
        promotion.DomainEvents.Should().Contain(e => e is PromotionRedeemedEvent);
    }

    [Fact]
    public void RegisterUsage_AtLimit_ShouldReturnFailure()
    {
        var percentage = Percentage.Create(10m).Value;
        var promotion = Promotion.CreatePercentageDiscount("LIMITED", percentage, ValidFrom, ValidUntil, usageLimit: 1).Value;
        promotion.RegisterUsage();

        var result = promotion.RegisterUsage();

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Promotion usage limit has been reached.");
    }

    [Fact]
    public void IsValidAt_AfterUsageLimitReached_ShouldReturnFalse()
    {
        var percentage = Percentage.Create(10m).Value;
        var promotion = Promotion.CreatePercentageDiscount("LIMITED", percentage, ValidFrom, ValidUntil, usageLimit: 1).Value;
        promotion.RegisterUsage();

        promotion.IsValidAt(WithinRange).Should().BeFalse();
    }

    [Fact]
    public void Deactivate_WhenActive_ShouldSucceed()
    {
        var percentage = Percentage.Create(10m).Value;
        var promotion = Promotion.CreatePercentageDiscount("TEN", percentage, ValidFrom, ValidUntil).Value;

        var result = promotion.Deactivate();

        result.IsSuccess.Should().BeTrue();
        promotion.IsActive.Should().BeFalse();
    }

    [Fact]
    public void Activate_WhenAlreadyActive_ShouldReturnFailure()
    {
        var percentage = Percentage.Create(10m).Value;
        var promotion = Promotion.CreatePercentageDiscount("TEN", percentage, ValidFrom, ValidUntil).Value;

        var result = promotion.Activate();

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Promotion is already active.");
    }
}
