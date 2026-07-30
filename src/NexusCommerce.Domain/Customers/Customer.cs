using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Customers;

public sealed class Customer : AggregateRoot<CustomerId>
{
    public string Name { get; private set; } = string.Empty;
    public Email Email { get; private set; } = null!;
    public DateTime RegisteredAt { get; private set; }

    private Customer() { }

    private Customer(CustomerId id, string name, Email email) : base(id)
    {
        Name = name;
        Email = email;
        RegisteredAt = DateTime.UtcNow;
    }

    public static Result<Customer> Create(string name, Email email)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Result.Failure<Customer>("Customer name is required.");

        if (name.Length is < 2 or > 150)
            return Result.Failure<Customer>("Customer name must be between 2 and 150 characters.");

        var customer = new Customer(CustomerId.New(), name.Trim(), email);
        customer.AddDomainEvent(new CustomerRegisteredEvent(customer.Id, email, customer.RegisteredAt));

        return Result.Success(customer);
    }

    /// <summary>
    /// CORREÇÃO: antes não disparava nenhum Domain Event — a única mutação do
    /// projeto inteiro que não gerava um fato. Só dispara
    /// CustomerEmailChangedEvent quando o e-mail realmente muda; repetir o
    /// mesmo e-mail continua retornando sucesso (idempotente), mas sem gerar
    /// um "fato" que não aconteceu de verdade.
    /// </summary>
    public Result ChangeEmail(Email newEmail)
    {
        if (Email == newEmail)
            return Result.Success();

        var oldEmail = Email;
        Email = newEmail;
        AddDomainEvent(new CustomerEmailChangedEvent(Id, oldEmail, newEmail));

        return Result.Success();
    }
}
