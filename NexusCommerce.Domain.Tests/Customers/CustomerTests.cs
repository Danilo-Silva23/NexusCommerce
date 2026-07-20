using FluentAssertions;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Tests.Common;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Domain.Tests.Customers;

public class CustomerTests
{
    [Fact]
    public void Create_WithValidData_ShouldSucceedAndRaiseEvent()
    {
        var email = TestBuilders.ValidEmail();

        var result = Customer.Create("Danilo Silva", email);

        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be("Danilo Silva");
        result.Value.Email.Should().Be(email);
        result.Value.DomainEvents.Should().ContainSingle(e => e is CustomerRegisteredEvent);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("A")]
    public void Create_WithInvalidName_ShouldReturnFailure(string invalidName)
    {
        var result = Customer.Create(invalidName, TestBuilders.ValidEmail());

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Create_WithNameExceedingMaxLength_ShouldReturnFailure()
    {
        var longName = new string('A', 151);

        var result = Customer.Create(longName, TestBuilders.ValidEmail());

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Customer name must be between 2 and 150 characters.");
    }

    [Fact]
    public void ChangeEmail_ShouldUpdateEmailValue()
    {
        var customer = Customer.Create("Danilo Silva", TestBuilders.ValidEmail()).Value;
        var newEmail = Email.Create("novo.email@nexuscommerce.com").Value;

        var result = customer.ChangeEmail(newEmail);

        result.IsSuccess.Should().BeTrue();
        customer.Email.Should().Be(newEmail);
    }
}
