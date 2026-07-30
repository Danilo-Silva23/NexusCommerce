using FluentAssertions;
using NexusCommerce.Application.Customers.Commands;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Application.Tests.Customers;

public class ChangeCustomerEmailCommandHandlerTests
{
    [Fact]
    public async Task Handle_WithValidNewEmail_ShouldUpdate()
    {
        var customerRepo = new FakeCustomerRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var customer = Customer.Create("Danilo Silva", Email.Create("danilo@nexuscommerce.com").Value).Value;
        customerRepo.Seed(customer);

        var handler = new ChangeCustomerEmailCommandHandler(customerRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ChangeCustomerEmailCommand(customer.Id.Value, "novo@nexuscommerce.com"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        customer.Email.Value.Should().Be("novo@nexuscommerce.com");
    }

    [Fact]
    public async Task Handle_WhenCustomerNotFound_ShouldReturnFailure()
    {
        var customerRepo = new FakeCustomerRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new ChangeCustomerEmailCommandHandler(customerRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ChangeCustomerEmailCommand(Guid.NewGuid(), "novo@nexuscommerce.com"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Customer not found.");
    }

    [Fact]
    public async Task Handle_WithInvalidEmailFormat_ShouldReturnFailure()
    {
        var customerRepo = new FakeCustomerRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var customer = Customer.Create("Danilo Silva", Email.Create("danilo@nexuscommerce.com").Value).Value;
        customerRepo.Seed(customer);

        var handler = new ChangeCustomerEmailCommandHandler(customerRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ChangeCustomerEmailCommand(customer.Id.Value, "invalido"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WithEmailAlreadyUsedByAnotherCustomer_ShouldReturnFailure()
    {
        var customerRepo = new FakeCustomerRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var customer = Customer.Create("Danilo Silva", Email.Create("danilo@nexuscommerce.com").Value).Value;
        var otherCustomer = Customer.Create("Outro Cliente", Email.Create("outro@nexuscommerce.com").Value).Value;
        customerRepo.Seed(customer);
        customerRepo.Seed(otherCustomer);

        var handler = new ChangeCustomerEmailCommandHandler(customerRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ChangeCustomerEmailCommand(customer.Id.Value, "outro@nexuscommerce.com"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A customer with this email is already registered.");
    }

    [Fact]
    public async Task Handle_WithSameEmailSameCustomer_ShouldSucceed()
    {
        var customerRepo = new FakeCustomerRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var customer = Customer.Create("Danilo Silva", Email.Create("danilo@nexuscommerce.com").Value).Value;
        customerRepo.Seed(customer);

        var handler = new ChangeCustomerEmailCommandHandler(customerRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new ChangeCustomerEmailCommand(customer.Id.Value, "danilo@nexuscommerce.com"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
    }
}
