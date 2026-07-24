namespace NexusCommerce.Domain.Enums;

public enum ShipmentStatus
{
    /// <summary>Shipment criado, aguardando despacho pela transportadora.</summary>
    Pending = 0,

    /// <summary>Transportadora coletou o pacote e gerou código de rastreio.</summary>
    Dispatched = 1,

    /// <summary>Pacote em trânsito rumo ao destino (atualizado via webhook/ACL da transportadora).</summary>
    InTransit = 2,

    /// <summary>Entrega concluída com sucesso.</summary>
    Delivered = 3,

    /// <summary>Falha na entrega (extravio, endereço incorreto, recusa do destinatário, etc).</summary>
    Failed = 4
}
