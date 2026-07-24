namespace NexusCommerce.Domain.Enums;

public enum DiscountType
{
    /// <summary>Desconto percentual sobre o total do pedido (ex: 15% off).</summary>
    Percentage = 0,

    /// <summary>Desconto de valor fixo, na mesma moeda do pedido (ex: R$ 20 off).</summary>
    FixedAmount = 1
}
