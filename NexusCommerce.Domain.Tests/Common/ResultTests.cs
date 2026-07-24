using FluentAssertions;
using NexusCommerce.Domain.Common;
using Xunit;

namespace NexusCommerce.Domain.Tests.Common;

public class ResultTests
{
    [Fact]
    public void Success_ShouldHaveNoError()
    {
        var result = Result.Success();

        result.IsSuccess.Should().BeTrue();
        result.IsFailure.Should().BeFalse();
        result.Error.Should().BeEmpty();
    }

    [Fact]
    public void Failure_ShouldCarryErrorMessage()
    {
        var result = Result.Failure("Something went wrong.");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Something went wrong.");
    }

    [Fact]
    public void GenericSuccess_ShouldExposeValue()
    {
        var result = Result.Success(42);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(42);
    }

    [Fact]
    public void GenericFailure_AccessingValue_ShouldThrow()
    {
        var result = Result.Failure<int>("Invalid.");

        var act = () => result.Value;

        act.Should().Throw<InvalidOperationException>();
    }
}
