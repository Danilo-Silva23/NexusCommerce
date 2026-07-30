using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Customers;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Customers.Commands;

public sealed class ChangeCustomerEmailCommandHandler(
    ICustomerRepository customerRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<ChangeCustomerEmailCommand, Result>
{
    public async Task<Result> Handle(ChangeCustomerEmailCommand request, CancellationToken cancellationToken)
    {
        var idResult = CustomerId.Create(request.CustomerId);
        if (idResult.IsFailure)
            return Result.Failure(idResult.Error);

        var customer = await customerRepository.GetByIdAsync(idResult.Value, cancellationToken);
        if (customer is null)
            return Result.Failure("Customer not found.", ErrorType.NotFound);

        var emailResult = Email.Create(request.NewEmail);
        if (emailResult.IsFailure)
            return Result.Failure(emailResult.Error);

        var existingCustomer = await customerRepository.GetByEmailAsync(emailResult.Value, cancellationToken);
        if (existingCustomer is not null && existingCustomer.Id != customer.Id)
            return Result.Failure("A customer with this email is already registered.", ErrorType.Conflict);

        var changeResult = customer.ChangeEmail(emailResult.Value);
        if (changeResult.IsFailure)
            return changeResult;

        customerRepository.Update(customer);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(customer.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(customer.DomainEvents, cancellationToken);
        customer.ClearDomainEvents();

        return Result.Success();
    }
}
