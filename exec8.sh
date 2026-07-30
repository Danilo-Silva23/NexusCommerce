#!/bin/bash
set -e

DOMAIN_PROJ=$(find . -iname "NexusCommerce.Domain.csproj" | head -n 1)
APP_PROJ=$(find . -iname "NexusCommerce.Application.csproj" | head -n 1)
INFRA_PROJ=$(find . -iname "NexusCommerce.Infrastructure.csproj" | head -n 1)
DOMAIN_TEST_PROJ=$(find . \( -iname "NexusCommerce.Domain.Tests.csproj" -o -iname "NexusCommerce.Domain.UnitTests.csproj" \) | head -n 1)

if [ -z "$DOMAIN_PROJ" ] || [ -z "$APP_PROJ" ] || [ -z "$INFRA_PROJ" ]; then
  echo "Domain, Application ou Infrastructure não encontrados. Rode a partir da raiz da solution."
  exit 1
fi

DOMAIN_DIR=$(dirname "$DOMAIN_PROJ")
APP_DIR=$(dirname "$APP_PROJ")
INFRA_DIR=$(dirname "$INFRA_PROJ")

# =========================================================
# 1) Customer.ChangeEmail — agora dispara CustomerEmailChangedEvent
# =========================================================

cat > "$DOMAIN_DIR/Events/CustomerEvents.cs" << 'EOF'
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Events;

public sealed record CustomerRegisteredEvent(CustomerId CustomerId, Email Email, DateTime RegisteredAt) : DomainEvent;

public sealed record CustomerEmailChangedEvent(CustomerId CustomerId, Email OldEmail, Email NewEmail) : DomainEvent;
EOF

cat > "$DOMAIN_DIR/Customers/Customer.cs" << 'EOF'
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
EOF

# =========================================================
# 2) PaymentId — VO novo, mesmo template de OrderId/ProductId
# =========================================================

cat > "$DOMAIN_DIR/ValueObjects/PaymentId.cs" << 'EOF'
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Domain.ValueObjects;

public sealed record PaymentId
{
    public Guid Value { get; }

    private PaymentId(Guid value) => Value = value;

    public static Result<PaymentId> Create(Guid value)
    {
        if (value == Guid.Empty)
            return Result.Failure<PaymentId>("PaymentId cannot be empty.");

        return Result.Success(new PaymentId(value));
    }

    public static PaymentId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
EOF

# =========================================================
# 3) Payment — Id agora é PaymentId, não Guid cru
# =========================================================

cat > "$DOMAIN_DIR/Events/PaymentEvents.cs" << 'EOF'
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Events;

public sealed record PaymentInitiatedEvent(PaymentId PaymentId, OrderId OrderId, Money Amount) : DomainEvent;

public sealed record PaymentConfirmedEvent(PaymentId PaymentId, OrderId OrderId, string TransactionId) : DomainEvent;

public sealed record PaymentFailedEvent(PaymentId PaymentId, OrderId OrderId, string FailureReason) : DomainEvent;
EOF

cat > "$DOMAIN_DIR/Payments/Payment.cs" << 'EOF'
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Payments;

public sealed class Payment : AggregateRoot<PaymentId>
{
    public OrderId OrderId { get; private set; } = null!;
    public Money Amount { get; private set; } = null!;
    public PaymentStatus Status { get; private set; }
    public string? TransactionId { get; private set; }
    public string? FailureReason { get; private set; }
    public DateTime InitiatedAt { get; private set; }
    public DateTime? ResolvedAt { get; private set; }

    private Payment() { }

    private Payment(PaymentId id, OrderId orderId, Money amount) : base(id)
    {
        OrderId = orderId;
        Amount = amount;
        Status = PaymentStatus.Initiated;
        InitiatedAt = DateTime.UtcNow;
    }

    public static Payment Initiate(OrderId orderId, Money amount)
    {
        var payment = new Payment(PaymentId.New(), orderId, amount);
        payment.AddDomainEvent(new PaymentInitiatedEvent(payment.Id, orderId, amount));
        return payment;
    }

    public Result Confirm(string transactionId)
    {
        if (Status != PaymentStatus.Initiated)
            return Result.Failure("Only initiated payments can be confirmed.");

        if (string.IsNullOrWhiteSpace(transactionId))
            return Result.Failure("Transaction id is required to confirm a payment.");

        Status = PaymentStatus.Confirmed;
        TransactionId = transactionId;
        ResolvedAt = DateTime.UtcNow;

        AddDomainEvent(new PaymentConfirmedEvent(Id, OrderId, transactionId));

        return Result.Success();
    }

    public Result Fail(string failureReason)
    {
        if (Status != PaymentStatus.Initiated)
            return Result.Failure("Only initiated payments can fail.");

        if (string.IsNullOrWhiteSpace(failureReason))
            return Result.Failure("Failure reason is required.");

        Status = PaymentStatus.Failed;
        FailureReason = failureReason;
        ResolvedAt = DateTime.UtcNow;

        AddDomainEvent(new PaymentFailedEvent(Id, OrderId, failureReason));

        return Result.Success();
    }
}
EOF

cat > "$DOMAIN_DIR/Payments/IPaymentRepository.cs" << 'EOF'
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Payments;

public interface IPaymentRepository : IRepository<Payment, PaymentId>
{
    Task<Payment?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken = default);
}
EOF

# =========================================================
# 4) Application — handlers de Payment ajustados pro novo ID
#    (e ganham de brinde a validação PaymentId.Create que
#    ConfirmPayment/FailPayment NÃO faziam antes — outra
#    inconsistência que só apareceu ao tipar o ID)
# =========================================================

cat > "$APP_DIR/Payments/Commands/InitiatePaymentCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Payments.Commands;

public sealed class InitiatePaymentCommandHandler(
    IOrderRepository orderRepository,
    IPaymentRepository paymentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<InitiatePaymentCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(InitiatePaymentCommand request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure<Guid>(orderIdResult.Error);

        var order = await orderRepository.GetByIdAsync(orderIdResult.Value, cancellationToken);
        if (order is null)
            return Result.Failure<Guid>("Order not found.", ErrorType.NotFound);

        if (order.Status != OrderStatus.Pending)
            return Result.Failure<Guid>($"Payment can only be initiated for pending orders. Current status: {order.Status}.");

        var existingPayment = await paymentRepository.GetByOrderIdAsync(orderIdResult.Value, cancellationToken);
        if (existingPayment is not null && existingPayment.Status == PaymentStatus.Initiated)
            return Result.Failure<Guid>("A payment is already in progress for this order.", ErrorType.Conflict);

        var payment = Payment.Initiate(orderIdResult.Value, order.Total);

        await paymentRepository.AddAsync(payment, cancellationToken);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return Result.Failure<Guid>(commitResult.Error, commitResult.ErrorType);

        await eventPublisher.PublishAsync(payment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(payment.DomainEvents, cancellationToken);
        payment.ClearDomainEvents();

        return Result.Success(payment.Id.Value);
    }
}
EOF

cat > "$APP_DIR/Payments/Commands/ConfirmPaymentCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Payments.Commands;

public sealed class ConfirmPaymentCommandHandler(
    IPaymentRepository paymentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<ConfirmPaymentCommand, Result>
{
    public async Task<Result> Handle(ConfirmPaymentCommand request, CancellationToken cancellationToken)
    {
        // CORREÇÃO: antes ia direto pro repositório com o Guid cru, sem
        // validar — o único handler do projeto que pulava esse passo.
        var paymentIdResult = PaymentId.Create(request.PaymentId);
        if (paymentIdResult.IsFailure)
            return Result.Failure(paymentIdResult.Error);

        var payment = await paymentRepository.GetByIdAsync(paymentIdResult.Value, cancellationToken);
        if (payment is null)
            return Result.Failure("Payment not found.", ErrorType.NotFound);

        var confirmResult = payment.Confirm(request.TransactionId);
        if (confirmResult.IsFailure)
            return confirmResult;

        paymentRepository.Update(payment);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(payment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(payment.DomainEvents, cancellationToken);
        payment.ClearDomainEvents();

        return Result.Success();
    }
}
EOF

cat > "$APP_DIR/Payments/Commands/FailPaymentCommandHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Common;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Payments.Commands;

public sealed class FailPaymentCommandHandler(
    IPaymentRepository paymentRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IDomainEventDispatcher domainEventDispatcher) : IRequestHandler<FailPaymentCommand, Result>
{
    public async Task<Result> Handle(FailPaymentCommand request, CancellationToken cancellationToken)
    {
        var paymentIdResult = PaymentId.Create(request.PaymentId);
        if (paymentIdResult.IsFailure)
            return Result.Failure(paymentIdResult.Error);

        var payment = await paymentRepository.GetByIdAsync(paymentIdResult.Value, cancellationToken);
        if (payment is null)
            return Result.Failure("Payment not found.", ErrorType.NotFound);

        var failResult = payment.Fail(request.FailureReason);
        if (failResult.IsFailure)
            return failResult;

        paymentRepository.Update(payment);

        var commitResult = await unitOfWork.CommitOrConflictAsync(cancellationToken);
        if (commitResult.IsFailure)
            return commitResult;

        await eventPublisher.PublishAsync(payment.DomainEvents, cancellationToken);
        await domainEventDispatcher.DispatchAsync(payment.DomainEvents, cancellationToken);
        payment.ClearDomainEvents();

        return Result.Success();
    }
}
EOF

cat > "$APP_DIR/Payments/Queries/GetPaymentByOrderIdQueryHandler.cs" << 'EOF'
using MediatR;
using NexusCommerce.Application.Payments.DTOs;
using NexusCommerce.Domain.Common;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Application.Payments.Queries;

public sealed class GetPaymentByOrderIdQueryHandler(IPaymentRepository paymentRepository)
    : IRequestHandler<GetPaymentByOrderIdQuery, Result<PaymentDto>>
{
    public async Task<Result<PaymentDto>> Handle(GetPaymentByOrderIdQuery request, CancellationToken cancellationToken)
    {
        var orderIdResult = OrderId.Create(request.OrderId);
        if (orderIdResult.IsFailure)
            return Result.Failure<PaymentDto>(orderIdResult.Error);

        var payment = await paymentRepository.GetByOrderIdAsync(orderIdResult.Value, cancellationToken);
        if (payment is null)
            return Result.Failure<PaymentDto>("Payment not found for this order.", ErrorType.NotFound);

        var dto = new PaymentDto(
            payment.Id.Value,
            payment.OrderId.Value,
            payment.Amount.Amount,
            payment.Amount.Currency,
            payment.Status.ToString(),
            payment.TransactionId,
            payment.FailureReason,
            payment.InitiatedAt,
            payment.ResolvedAt);

        return Result.Success(dto);
    }
}
EOF

# =========================================================
# 5) Infrastructure — PaymentConfiguration ganha converter,
#    EfPaymentRepository troca Guid por PaymentId
# =========================================================

cat > "$INFRA_DIR/Persistence/Configurations/PaymentConfiguration.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.ValueObjects;
using NexusCommerce.Infrastructure.Persistence.Conversions;

namespace NexusCommerce.Infrastructure.Persistence.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments");
        builder.HasKey(p => p.Id);

        // CORREÇÃO: Payment.Id agora é PaymentId (tipado), mesmo padrão dos
        // outros 6 aggregates. A coluna no banco continua uuid — só ganhou
        // o converter do lado C#, não deveria gerar diff de schema real.
        builder.Property(p => p.Id)
            .HasConversion(new StronglyTypedIdValueConverter<PaymentId>(id => id.Value, guid => PaymentId.Create(guid).Value))
            .ValueGeneratedNever();

        builder.Property(p => p.OrderId)
            .HasConversion(new StronglyTypedIdValueConverter<OrderId>(id => id.Value, guid => OrderId.Create(guid).Value))
            .IsRequired();

        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.TransactionId).HasMaxLength(100);
        builder.Property(p => p.FailureReason).HasMaxLength(500);
        builder.Property(p => p.InitiatedAt).IsRequired();
        builder.Property(p => p.ResolvedAt);
        builder.Property(p => p.Version).IsConcurrencyToken();

        builder.OwnsOne(p => p.Amount, b => b.ConfigureMoney());

        builder.HasIndex(p => p.OrderId);
    }
}
EOF

cat > "$INFRA_DIR/Persistence/Repositories/EfPaymentRepository.cs" << 'EOF'
using Microsoft.EntityFrameworkCore;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Infrastructure.Persistence.Repositories;

public sealed class EfPaymentRepository(AppDbContext dbContext) : IPaymentRepository
{
    public async Task<Payment?> GetByIdAsync(PaymentId id, CancellationToken cancellationToken = default) =>
        await dbContext.Payments.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<Payment?> GetByOrderIdAsync(OrderId orderId, CancellationToken cancellationToken = default) =>
        await dbContext.Payments.FirstOrDefaultAsync(p => p.OrderId == orderId, cancellationToken);

    public async Task AddAsync(Payment aggregate, CancellationToken cancellationToken = default) =>
        await dbContext.Payments.AddAsync(aggregate, cancellationToken);

    public void Update(Payment aggregate) => dbContext.Payments.Update(aggregate);

    public void Remove(Payment aggregate) => dbContext.Payments.Remove(aggregate);
}
EOF

# =========================================================
# 6) Domain.Tests — CustomerTests ganha os 2 testes do evento novo
# =========================================================

if [ -n "$DOMAIN_TEST_PROJ" ]; then
  DOMAIN_TEST_DIR=$(dirname "$DOMAIN_TEST_PROJ")

  cat > "$DOMAIN_TEST_DIR/Customers/CustomerTests.cs" << 'EOF'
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
    public void ChangeEmail_ToNewValue_ShouldUpdateEmailAndRaiseEvent()
    {
        var customer = Customer.Create("Danilo Silva", TestBuilders.ValidEmail()).Value;
        customer.ClearDomainEvents();
        var newEmail = Email.Create("novo.email@nexuscommerce.com").Value;

        var result = customer.ChangeEmail(newEmail);

        result.IsSuccess.Should().BeTrue();
        customer.Email.Should().Be(newEmail);

        var domainEvent = customer.DomainEvents.Should().ContainSingle(e => e is CustomerEmailChangedEvent)
            .Which.Should().BeOfType<CustomerEmailChangedEvent>().Subject;
        domainEvent.OldEmail.Value.Should().Be("cliente@nexuscommerce.com");
        domainEvent.NewEmail.Should().Be(newEmail);
    }

    [Fact]
    public void ChangeEmail_ToSameValue_ShouldSucceedWithoutRaisingEvent()
    {
        var email = TestBuilders.ValidEmail();
        var customer = Customer.Create("Danilo Silva", email).Value;
        customer.ClearDomainEvents();

        var result = customer.ChangeEmail(email);

        result.IsSuccess.Should().BeTrue();
        customer.DomainEvents.Should().BeEmpty();
    }
}
EOF
fi

dotnet build "$DOMAIN_PROJ"
dotnet build "$APP_PROJ"
dotnet build "$INFRA_PROJ"

if [ -n "$DOMAIN_TEST_PROJ" ]; then
  dotnet build "$DOMAIN_TEST_PROJ"
  dotnet test "$DOMAIN_TEST_PROJ"
fi