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
