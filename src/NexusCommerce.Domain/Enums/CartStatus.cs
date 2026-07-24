namespace NexusCommerce.Domain.Enums;

public enum CartStatus
{
    /// <summary>Carrinho aberto, aceita adição/remoção/alteração de itens.</summary>
    Active = 0,

    /// <summary>Carrinho já convertido em Order no checkout — imutável a partir daqui.</summary>
    Converted = 1,

    /// <summary>Carrinho expirou por TTL sem conversão em pedido (abandono).</summary>
    Expired = 2
}
