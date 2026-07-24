using FluentAssertions;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Domain.Tests.Common;

public class MoneyTests
{
    [Fact]
    public void Create_WithValidAmount_ShouldSucceed()
    {
        var result = MoneyFactory.Create(100.505m, "BRL");

        result.IsSuccess.Should().BeTrue();
        result.Value.Amount.Should().Be(100.51m);
        result.Value.Currency.Should().Be("BRL");
    }

    [Fact]
    public void Create_WithNegativeAmount_ShouldReturnFailure()
    {
        var result = MoneyFactory.Create(-1m);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Money amount cannot be negative.");
    }

    [Fact]
    public void Create_ExceedingMaxAmount_ShouldReturnFailure()
    {
        var result = MoneyFactory.Create(MoneyFactory.MaxAmount + 1);

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Create_WithUnsupportedCurrency_ShouldReturnFailure()
    {
        var result = MoneyFactory.Create(10m, "XYZ");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Currency 'XYZ' is not supported.");
    }

    [Fact]
    public void Add_WithSameCurrency_ShouldSumAmounts()
    {
        var a = MoneyFactory.Create(50m).Value;
        var b = MoneyFactory.Create(30m).Value;

        var result = a + b;

        result.Amount.Should().Be(80m);
    }

    [Fact]
    public void Add_WithDifferentCurrencies_ShouldThrow()
    {
        var a = MoneyFactory.Create(50m, "BRL").Value;
        var b = MoneyFactory.Create(30m, "USD").Value;

        var act = () => a + b;

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Subtract_ResultingNegative_ShouldReturnFailure()
    {
        var a = MoneyFactory.Create(30m).Value;
        var b = MoneyFactory.Create(50m).Value;

        var result = Money.Subtract(a, b);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Resulting amount cannot be negative.");
    }

    [Fact]
    public void Subtract_ResultingZeroOrPositive_ShouldSucceed()
    {
        var a = MoneyFactory.Create(50m).Value;
        var b = MoneyFactory.Create(30m).Value;

        var result = Money.Subtract(a, b);

        result.IsSuccess.Should().BeTrue();
        result.Value.Amount.Should().Be(20m);
    }

    [Fact]
    public void Multiply_ByFactor_ShouldScaleAndRound()
    {
        var money = MoneyFactory.Create(100m).Value;

        var result = money * 0.155m;

        result.Amount.Should().Be(15.5m);
    }

    [Fact]
    public void IsZero_WhenAmountIsZero_ShouldReturnTrue()
    {
        var money = MoneyFactory.Zero();

        money.IsZero().Should().BeTrue();
    }
}
