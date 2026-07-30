using FluentAssertions;
using NexusCommerce.Application.Customers.Queries;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Application.Tests.Customers;

public class GetCustomerByIdQueryHandlerTests
{
    [Fact]
    public async Task Handle_WhenExists_ShouldReturnDto()
    {
        var customerRepo = new FakeCustomerRepository();
        var customer = Customer.Create("Danilo Silva", Email.Create("danilo@nexuscommerce.com").Value).Value;
        customerRepo.Seed(customer);

        var handler = new GetCustomerByIdQueryHandler(customerRepo);
        var result = await handler.Handle(new GetCustomerByIdQuery(customer.Id.Value), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be("Danilo Silva");
    }

    [Fact]
    public async Task Handle_WhenNotFound_ShouldReturnFailure()
    {
        var customerRepo = new FakeCustomerRepository();

        var handler = new GetCustomerByIdQueryHandler(customerRepo);
        var result = await handler.Handle(new GetCustomerByIdQuery(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Customer not found.");
    }
}

public class GetCustomerByEmailQueryHandlerTests
{
    [Fact]
    public async Task Handle_WhenExists_ShouldReturnDto()
    {
        var customerRepo = new FakeCustomerRepository();
        var customer = Customer.Create("Danilo Silva", Email.Create("danilo@nexuscommerce.com").Value).Value;
        customerRepo.Seed(customer);

        var handler = new GetCustomerByEmailQueryHandler(customerRepo);
        var result = await handler.Handle(new GetCustomerByEmailQuery("danilo@nexuscommerce.com"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Id.Should().Be(customer.Id.Value);
    }

    [Fact]
    public async Task Handle_WhenNotFound_ShouldReturnFailure()
    {
        var customerRepo = new FakeCustomerRepository();

        var handler = new GetCustomerByEmailQueryHandler(customerRepo);
        var result = await handler.Handle(new GetCustomerByEmailQuery("ninguem@nexuscommerce.com"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Customer not found.");
    }

    [Fact]
    public async Task Handle_WithInvalidEmailFormat_ShouldReturnFailure()
    {
        var customerRepo = new FakeCustomerRepository();

        var handler = new GetCustomerByEmailQueryHandler(customerRepo);
        var result = await handler.Handle(new GetCustomerByEmailQuery("invalido"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
    }
}
