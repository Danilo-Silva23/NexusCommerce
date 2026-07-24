using FluentAssertions;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Domain.Tests.Common;

public class AddressTests
{
    [Fact]
    public void Create_WithValidData_ShouldSucceedAndNormalizeZipCode()
    {
        var result = Address.Create("Rua Augusta", "100", "Consolação", "São Paulo", "sp", "01305-000");

        result.IsSuccess.Should().BeTrue();
        result.Value.State.Should().Be("SP");
        result.Value.ZipCode.Should().Be("01305000");
    }

    [Fact]
    public void Create_WithInvalidState_ShouldReturnFailure()
    {
        var result = Address.Create("Rua Augusta", "100", "Consolação", "São Paulo", "ZZ", "01305000");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("'ZZ' is not a valid Brazilian UF code.");
    }

    [Fact]
    public void Create_WithInvalidZipCode_ShouldReturnFailure()
    {
        var result = Address.Create("Rua Augusta", "100", "Consolação", "São Paulo", "SP", "123");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("ZipCode must contain exactly 8 digits.");
    }

    [Fact]
    public void Create_WithTooShortStreet_ShouldReturnFailure()
    {
        var result = Address.Create("Ru", "100", "Consolação", "São Paulo", "SP", "01305000");

        result.IsFailure.Should().BeTrue();
    }
}
