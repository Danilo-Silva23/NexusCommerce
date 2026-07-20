using FluentAssertions;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Payments;
using NexusCommerce.Domain.Tests.Common;
using Xunit;

namespace NexusCommerce.Domain.Tests.Payments;

public class PaymentTests
{
    [Fact]
    public void Initiate_ShouldCreatePaymentAsInitiatedAndRaiseEvent()
    {
        var orderId = TestBuilders.ValidOrderId();
        var amount = TestBuilders.ValidMoney(299.90m);

        var payment = Payment.Initiate(orderId, amount);

        payment.Status.Should().Be(PaymentStatus.Initiated);
        payment.OrderId.Should().Be(orderId);
        payment.Amount.Should().Be(amount);
        payment.DomainEvents.Should().ContainSingle(e => e is PaymentInitiatedEvent);
    }

    [Fact]
    public void Confirm_WhenInitiated_ShouldSucceedAndRaiseEvent()
    {
        var payment = Payment.Initiate(TestBuilders.ValidOrderId(), TestBuilders.ValidMoney());

        var result = payment.Confirm("txn_123456");

        result.IsSuccess.Should().BeTrue();
        payment.Status.Should().Be(PaymentStatus.Confirmed);
        payment.TransactionId.Should().Be("txn_123456");
        payment.ResolvedAt.Should().NotBeNull();
        payment.DomainEvents.Should().Contain(e => e is PaymentConfirmedEvent);
    }

    [Fact]
    public void Confirm_WithEmptyTransactionId_ShouldReturnFailure()
    {
        var payment = Payment.Initiate(TestBuilders.ValidOrderId(), TestBuilders.ValidMoney());

        var result = payment.Confirm(string.Empty);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Transaction id is required to confirm a payment.");
    }

    [Fact]
    public void Confirm_WhenAlreadyConfirmed_ShouldReturnFailure()
    {
        var payment = Payment.Initiate(TestBuilders.ValidOrderId(), TestBuilders.ValidMoney());
        payment.Confirm("txn_123456");

        var result = payment.Confirm("txn_999999");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Only initiated payments can be confirmed.");
    }

    [Fact]
    public void Fail_WhenInitiated_ShouldSucceedAndRaiseEvent()
    {
        var payment = Payment.Initiate(TestBuilders.ValidOrderId(), TestBuilders.ValidMoney());

        var result = payment.Fail("Cartão recusado pela operadora");

        result.IsSuccess.Should().BeTrue();
        payment.Status.Should().Be(PaymentStatus.Failed);
        payment.FailureReason.Should().Be("Cartão recusado pela operadora");
        payment.DomainEvents.Should().Contain(e => e is PaymentFailedEvent);
    }

    [Fact]
    public void Fail_WithEmptyReason_ShouldReturnFailure()
    {
        var payment = Payment.Initiate(TestBuilders.ValidOrderId(), TestBuilders.ValidMoney());

        var result = payment.Fail(string.Empty);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Failure reason is required.");
    }

    [Fact]
    public void Fail_WhenAlreadyResolved_ShouldReturnFailure()
    {
        var payment = Payment.Initiate(TestBuilders.ValidOrderId(), TestBuilders.ValidMoney());
        payment.Confirm("txn_123456");

        var result = payment.Fail("Tentativa tardia de falha");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Only initiated payments can fail.");
    }
}
