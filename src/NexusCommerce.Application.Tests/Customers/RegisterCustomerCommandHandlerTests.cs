using FluentAssertions;
using NexusCommerce.Application.Customers.Commands;
using NexusCommerce.Application.Tests.Fakes;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.ValueObjects;
using Xunit;

namespace NexusCommerce.Application.Tests.Customers;

public class RegisterCustomerCommandHandlerTests
{
    [Fact]
    public async Task Handle_WithValidData_ShouldRegisterAndPublishEvent()
    {
        var customerRepo = new FakeCustomerRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new RegisterCustomerCommandHandler(customerRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new RegisterCustomerCommand("Danilo Silva", "danilo@nexuscommerce.com"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        eventPublisher.PublishedEvents.Should().Contain(e => e is CustomerRegisteredEvent);
    }

    [Fact]
    public async Task Handle_WithInvalidEmail_ShouldReturnFailure()
    {
        var customerRepo = new FakeCustomerRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new RegisterCustomerCommandHandler(customerRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new RegisterCustomerCommand("Danilo Silva", "email-invalido"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        unitOfWork.CommitCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WithDuplicateEmail_ShouldReturnFailure()
    {
        var customerRepo = new FakeCustomerRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var existing = Customer.Create("Outro Cliente", Email.Create("danilo@nexuscommerce.com").Value).Value;
        customerRepo.Seed(existing);

        var handler = new RegisterCustomerCommandHandler(customerRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new RegisterCustomerCommand("Danilo Silva", "danilo@nexuscommerce.com"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("A customer with this email is already registered.");
    }

    [Fact]
    public async Task Handle_WithInvalidName_ShouldReturnFailure()
    {
        var customerRepo = new FakeCustomerRepository();
        var unitOfWork = new FakeUnitOfWork();
        var eventPublisher = new FakeEventPublisher();
        var dispatcher = new FakeDomainEventDispatcher();

        var handler = new RegisterCustomerCommandHandler(customerRepo, unitOfWork, eventPublisher, dispatcher);
        var result = await handler.Handle(new RegisterCustomerCommand("A", "danilo@nexuscommerce.com"), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
    }
}
