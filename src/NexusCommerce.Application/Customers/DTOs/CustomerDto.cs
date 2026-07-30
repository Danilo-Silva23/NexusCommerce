using NexusCommerce.Domain.Customers;

namespace NexusCommerce.Application.Customers.DTOs;

public sealed record CustomerDto(Guid Id, string Name, string Email, DateTime RegisteredAt);

internal static class CustomerMapper
{
    public static CustomerDto ToDto(Customer customer) => new(
        customer.Id.Value,
        customer.Name,
        customer.Email.Value,
        customer.RegisteredAt);
}
