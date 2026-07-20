#!/bin/bash
set -e

# 1. Localizar o projeto principal do Domain para criar a referência
DOMAIN_PROJ=$(find . -iname "NexusCommerce.Domain.csproj" | head -n 1)
if [ -z "$DOMAIN_PROJ" ]; then
  echo "Erro: O projeto principal 'NexusCommerce.Domain.csproj' não foi encontrado."
  echo "Por favor, rode este script a partir da raiz da solution."
  exit 1
fi

echo ">> Projeto de Domínio encontrado em: $DOMAIN_PROJ"

# 2. Definir o nome e caminho do novo projeto de testes
TEST_PROJ_NAME="NexusCommerce.Domain.Tests"
TEST_DIR="./$TEST_PROJ_NAME"

echo ">> Criando novo projeto xUnit em: $TEST_DIR"
# Removido o --nologo que causava o erro
winpty dotnet new xunit -o "$TEST_DIR"

# 3. Adicionar pacotes necessários e referências
echo ">> Adicionando o pacote FluentAssertions..."
winpty dotnet add "$TEST_DIR/$TEST_PROJ_NAME.csproj" package FluentAssertions

echo ">> Vinculando o projeto de testes ao projeto Domain..."
winpty dotnet add "$TEST_DIR/$TEST_PROJ_NAME.csproj" reference "$DOMAIN_PROJ"

# 4. Vincular à Solution (.sln) se ela existir na raiz
SLN_FILE=$(find . -maxdepth 2 -name "*.sln" | head -n 1)
if [ ! -z "$SLN_FILE" ]; then
  echo ">> Adicionando o projeto de testes à solution $SLN_FILE..."
  winpty dotnet sln "$SLN_FILE" add "$TEST_DIR/$TEST_PROJ_NAME.csproj"
fi

# 5. Criar a estrutura de pastas internas
mkdir -p "$TEST_DIR/Common"
mkdir -p "$TEST_DIR/Sales"
mkdir -p "$TEST_DIR/Catalog"
mkdir -p "$TEST_DIR/Customers"
mkdir -p "$TEST_DIR/Payments"

# 6. Criar os arquivos de testes com os códigos fornecidos
echo ">> Gerando arquivos de teste..."

cat > "$TEST_DIR/Common/TestBuilders.cs" << 'INNER_EOF'
using NexusCommerce.Domain.ValueObjects;

namespace NexusCommerce.Domain.Tests.Common;

internal static class TestBuilders
{
    public static Money ValidMoney(decimal amount = 100m, string currency = "BRL") =>
        MoneyFactory.Create(amount, currency).Value;

    public static Address ValidAddress() =>
        Address.Create("Rua Augusta", "100", "Consolação", "São Paulo", "SP", "01305000").Value;

    public static CustomerId ValidCustomerId() => CustomerId.New();

    public static ProductId ValidProductId() => ProductId.New();

    public static OrderId ValidOrderId() => OrderId.New();

    public static Quantity ValidQuantity(int value = 1) => Quantity.Create(value).Value;

    public static Email ValidEmail(string value = "cliente@nexuscommerce.com") => Email.Create(value).Value;
}
INNER_EOF

cat > "$TEST_DIR/Sales/OrderTests.cs" << 'INNER_EOF'
using FluentAssertions;
using NexusCommerce.Domain.Enums;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Sales;
using NexusCommerce.Domain.Tests.Common;
using Xunit;

namespace NexusCommerce.Domain.Tests.Sales;

public class OrderTests
{
    [Fact]
    public void Create_ShouldInitializeAsPendingWithZeroTotal()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());

        order.Status.Should().Be(OrderStatus.Pending);
        order.Total.IsZero().Should().BeTrue();
        order.Items.Should().BeEmpty();
    }

    [Fact]
    public void Create_ShouldRaiseOrderCreatedEvent()
    {
        var customerId = TestBuilders.ValidCustomerId();

        var order = Order.Create(customerId, TestBuilders.ValidAddress());

        var domainEvent = order.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<OrderCreatedEvent>().Subject;
        domainEvent.OrderId.Should().Be(order.Id);
        domainEvent.CustomerId.Should().Be(customerId);
    }

    [Fact]
    public void AddItem_NewProduct_ShouldAddItemAndRaiseEvent()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        var productId = TestBuilders.ValidProductId();

        var result = order.AddItem(productId, "Teclado Mecânico", TestBuilders.ValidMoney(50m), TestBuilders.ValidQuantity(2));

        result.IsSuccess.Should().BeTrue();
        order.Items.Should().ContainSingle(i => i.ProductId == productId && i.Quantity.Value == 2);
        order.DomainEvents.Should().Contain(e => e is OrderItemAddedEvent);
    }

    [Fact]
    public void AddItem_ExistingProduct_ShouldIncreaseQuantityWithoutDuplicating()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        var productId = TestBuilders.ValidProductId();
        var unitPrice = TestBuilders.ValidMoney(50m);

        order.AddItem(productId, "Teclado Mecânico", unitPrice, TestBuilders.ValidQuantity(2));
        var result = order.AddItem(productId, "Teclado Mecânico", unitPrice, TestBuilders.ValidQuantity(3));

        result.IsSuccess.Should().BeTrue();
        order.Items.Should().ContainSingle();
        order.Items.Single().Quantity.Value.Should().Be(5);
    }

    [Fact]
    public void AddItem_ShouldRecalculateTotal()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());

        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(50m), TestBuilders.ValidQuantity(2));

        order.Total.Amount.Should().Be(100m);
    }

    [Fact]
    public void AddItem_WhenOrderNotPending_ShouldReturnFailure()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());
        order.Confirm();

        var result = order.AddItem(TestBuilders.ValidProductId(), "Item B", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Only pending orders can be modified.");
    }

    [Fact]
    public void Confirm_WhenPendingWithItems_ShouldSucceedAndRaiseEvent()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());

        var result = order.Confirm();

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Confirmed);
        order.ConfirmedAt.Should().NotBeNull();
        order.DomainEvents.Should().Contain(e => e is OrderConfirmedEvent);
    }

    [Fact]
    public void Confirm_WithoutItems_ShouldReturnFailure()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());

        var result = order.Confirm();

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot confirm order without items.");
    }

    [Fact]
    public void Confirm_WhenAlreadyConfirmed_ShouldReturnFailure()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());
        order.Confirm();

        var result = order.Confirm();

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Only pending orders can be confirmed.");
    }

    [Theory]
    [InlineData(OrderStatus.Pending)]
    [InlineData(OrderStatus.Confirmed)]
    public void Cancel_WhenPendingOrConfirmed_ShouldSucceedAndRaiseEvent(OrderStatus initialStatus)
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());

        if (initialStatus == OrderStatus.Confirmed)
            order.Confirm();

        var result = order.Cancel("Cliente desistiu da compra");

        result.IsSuccess.Should().BeTrue();
        order.Status.Should().Be(OrderStatus.Cancelled);
        order.DomainEvents.Should().Contain(e => e is OrderCancelledEvent);
    }

    [Fact]
    public void Cancel_WhenAlreadyCancelled_ShouldReturnFailure()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());
        order.AddItem(TestBuilders.ValidProductId(), "Item A", TestBuilders.ValidMoney(), TestBuilders.ValidQuantity());
        order.Cancel("Motivo inicial");

        var result = order.Cancel("Segunda tentativa");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be($"Cannot cancel order with status {OrderStatus.Cancelled}.");
    }

    [Fact]
    public void Cancel_WithEmptyReason_ShouldReturnFailure()
    {
        var order = Order.Create(TestBuilders.ValidCustomerId(), TestBuilders.ValidAddress());

        var result = order.Cancel(string.Empty);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cancellation reason is required.");
    }
}
INNER_EOF

cat > "$TEST_DIR/Catalog/ProductTests.cs" << 'INNER_EOF'
using FluentAssertions;
using NexusCommerce.Domain.Catalog;
using NexusCommerce.Domain.Events;
using NexusCommerce.Domain.Tests.Common;
using Xunit;

namespace NexusCommerce.Domain.Tests.Catalog;

public class ProductTests
{
    [Fact]
    public void Create_WithValidData_ShouldSucceed()
    {
        var result = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10);

        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be("Mouse Gamer");
        result.Value.IsActive.Should().BeTrue();
        result.Value.Inventory.QuantityOnHand.Should().Be(10);
        result.Value.Inventory.AvailableQuantity.Should().Be(10);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("A")]
    public void Create_WithInvalidName_ShouldReturnFailure(string invalidName)
    {
        var result = Product.Create(invalidName, TestBuilders.ValidMoney(), 10);

        result.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Create_WithNameExceedingMaxLength_ShouldReturnFailure()
    {
        var longName = new string('A', 201);

        var result = Product.Create(longName, TestBuilders.ValidMoney(), 10);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Product name must be between 2 and 200 characters.");
    }

    [Fact]
    public void Create_WithNegativeInitialStock_ShouldReturnFailure()
    {
        var result = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(), -1);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Initial stock quantity cannot be negative.");
    }

    [Fact]
    public void ChangePrice_WhenActive_ShouldSucceed()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;

        var result = product.ChangePrice(TestBuilders.ValidMoney(180m));

        result.IsSuccess.Should().BeTrue();
        product.Price.Amount.Should().Be(180m);
    }

    [Fact]
    public void ChangePrice_WhenInactive_ShouldReturnFailure()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;
        product.Deactivate();

        var result = product.ChangePrice(TestBuilders.ValidMoney(180m));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot change price of an inactive product.");
    }

    [Fact]
    public void ReserveStock_WithSufficientStock_ShouldSucceedAndRaiseEvent()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;

        var result = product.ReserveStock(TestBuilders.ValidOrderId(), TestBuilders.ValidQuantity(4));

        result.IsSuccess.Should().BeTrue();
        product.Inventory.QuantityReserved.Should().Be(4);
        product.Inventory.AvailableQuantity.Should().Be(6);
        product.DomainEvents.Should().Contain(e => e is ProductStockReservedEvent);
    }

    [Fact]
    public void ReserveStock_WithInsufficientStock_ShouldReturnFailure()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 3).Value;

        var result = product.ReserveStock(TestBuilders.ValidOrderId(), TestBuilders.ValidQuantity(5));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Insufficient stock available for reservation.");
    }

    [Fact]
    public void ReserveStock_WhenInactive_ShouldReturnFailure()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;
        product.Deactivate();

        var result = product.ReserveStock(TestBuilders.ValidOrderId(), TestBuilders.ValidQuantity(1));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot reserve stock for an inactive product.");
    }

    [Fact]
    public void ReserveStock_DepletingAllAvailableStock_ShouldRaiseStockDepletedEvent()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 5).Value;

        product.ReserveStock(TestBuilders.ValidOrderId(), TestBuilders.ValidQuantity(5));

        product.DomainEvents.Should().Contain(e => e is ProductStockDepletedEvent);
    }

    [Fact]
    public void ReleaseStock_ShouldReduceReservedQuantityAndRaiseEvent()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;
        var orderId = TestBuilders.ValidOrderId();
        product.ReserveStock(orderId, TestBuilders.ValidQuantity(4));

        var result = product.ReleaseStock(orderId, TestBuilders.ValidQuantity(4));

        result.IsSuccess.Should().BeTrue();
        product.Inventory.QuantityReserved.Should().Be(0);
        product.Inventory.AvailableQuantity.Should().Be(10);
        product.DomainEvents.Should().Contain(e => e is ProductStockReleasedEvent);
    }

    [Fact]
    public void ReleaseStock_MoreThanReserved_ShouldReturnFailure()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;
        var orderId = TestBuilders.ValidOrderId();
        product.ReserveStock(orderId, TestBuilders.ValidQuantity(2));

        var result = product.ReleaseStock(orderId, TestBuilders.ValidQuantity(3));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot release more stock than currently reserved.");
    }

    [Fact]
    public void CommitReservedStock_ShouldReduceOnHandAndReservedQuantities()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;
        product.ReserveStock(TestBuilders.ValidOrderId(), TestBuilders.ValidQuantity(4));

        var result = product.CommitReservedStock(TestBuilders.ValidQuantity(4));

        result.IsSuccess.Should().BeTrue();
        product.Inventory.QuantityOnHand.Should().Be(6);
        product.Inventory.QuantityReserved.Should().Be(0);
    }

    [Fact]
    public void CommitReservedStock_MoreThanReserved_ShouldReturnFailure()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;
        product.ReserveStock(TestBuilders.ValidOrderId(), TestBuilders.ValidQuantity(2));

        var result = product.CommitReservedStock(TestBuilders.ValidQuantity(3));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Cannot commit more stock than currently reserved.");
    }

    [Fact]
    public void Deactivate_WhenActive_ShouldSucceed()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;

        var result = product.Deactivate();

        result.IsSuccess.Should().BeTrue();
        product.IsActive.Should().BeFalse();
    }

    [Fact]
    public void Deactivate_WhenAlreadyInactive_ShouldReturnFailure()
    {
        var product = Product.Create("Mouse Gamer", TestBuilders.ValidMoney(150m), 10).Value;
        product.Deactivate();

        var result = product.Deactivate();

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Product is already inactive.");
    }
}
INNER_EOF

cat > "$TEST_DIR/Customers/CustomerTests.cs" << 'INNER_EOF'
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
INNER_EOF

cat > "$TEST_DIR/Payments/PaymentTests.cs" << 'INNER_EOF'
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
INNER_EOF

# 7. Executar os testes
echo ">> Executando dotnet test..."
winpty dotnet test "$TEST_DIR/$TEST_PROJ_NAME.csproj"
