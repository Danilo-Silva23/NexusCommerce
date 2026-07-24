# 📘 Linguagem Ubíqua - NexusCommerce

> **Propósito:** Alinhar código, negócio e comunicação entre desenvolvedores em uma única linguagem consistente.
> **Público:** Desenvolvedores, Product Owners, Stakeholders de negócio.
> **Versão:** 1.0

---

## 1. Glossário de Termos de Domínio

| Termo | Definição (Negócio) | Representação no Código |
|-------|---------------------|-------------------------|
| **Produto** | Item comercializável com preço, estoque e catálogo. Não pode ser vendido se estiver fora de estoque. | `Product` (Aggregate Root) |
| **Pedido** | Transação comercial que reserva produtos e gera obrigação de pagamento e entrega. | `Order` (Aggregate Root) |
| **Item do Pedido** | Linha individual dentro de um pedido, vinculando um produto específico a uma quantidade e preço unitário. | `OrderItem` (Entity) |
| **Preço** | Valor monetário de um produto, sempre associado a uma moeda. | `Money` (Value Object) |
| **Endereço** | Localização física para entrega ou faturamento, com regras de formatação específicas do Brasil. | `Address` (Value Object) |
| **Cliente** | Consumidor final que realiza pedidos. Possui dados cadastrais e histórico. | `Customer` (Aggregate Root) |
| **Pagamento** | Transação financeira que liquida total ou parte de um pedido. | `Payment` (Aggregate Root) |
| **Estoque** | Quantidade disponível de um produto para venda imediata. | `Inventory` (Entity dentro de Product) |
| **Catálogo** | Coleção de produtos disponíveis para venda. | `Catalog` (bounded context) |
| **Carrinho** | Cesta temporária de produtos antes da conversão em pedido. | `ShoppingCart` (bounded context) |

---

## 2. Regras de Nomeação (Naming Conventions)

### 2.1 Entities

**Regra:** Nomes substantivos, no singular, refletindo identidade única.

| ✅ Correto | ❌ Incorreto | Por quê |
|------------|--------------|---------|
| `Order` | `Orders`, `OrderEntity` | Entidade tem identidade, não é coleção |
| `OrderItem` | `Item`, `OrderDetails` | Especifica contexto e responsabilidade |
| `Product` | `Prod`, `Produto` | Inglês como padrão do código |

### 2.2 Value Objects

**Regra:** Nomes que descrevem conceitos sem identidade, preferencialmente imutáveis (`record`).

| ✅ Correto | ❌ Incorreto | Por quê |
|------------|--------------|---------|
| `Money` | `Price`, `Decimal`, `double` | VO encapsula valor + moeda + regras |
| `Address` | `String`, `LocationData` | VO com validação embutida |
| `CustomerId` | `Guid`, `int` | Tipificação forte para IDs |

### 2.3 Commands (Escrita - CQRS)

**Regra:** Verbo no imperativo + substantivo + sufixo `Command`. Intenção de ação.

| ✅ Correto | ❌ Incorreto | Por quê |
|------------|--------------|---------|
| `CreateOrderCommand` | `OrderCommand`, `NewOrder` | Verbo explícita ação |
| `AddItemToOrderCommand` | `UpdateOrderCommand` | Específico, não genérico |
| `ConfirmPaymentCommand` | `PaymentCommand` | Intenção clara |

### 2.4 Queries (Leitura - CQRS)

**Regra:** Substantivo ou pergunta + sufixo `Query`. Intenção de consulta.

| ✅ Correto | ❌ Incorreto | Por quê |
|------------|--------------|---------|
| `GetOrderByIdQuery` | `OrderQuery`, `FindOrder` | `Get` indica leitura sem efeito colateral |
| `GetCustomerOrdersQuery` | `CustomerOrdersQuery` | Clareza na intenção |
| `GetProductAvailabilityQuery` | `CheckStockQuery` | Query não deve soar como comando |

### 2.5 Events (Domínio e Integração)

**Regra:** Substantivo no passado + sufixo `Event`. Fato consumado.

| ✅ Correto | ❌ Incorreto | Por quê |
|------------|--------------|---------|
| `OrderCreatedEvent` | `OrderCreateEvent`, `CreateOrderEvent` | Evento = fato passado |
| `PaymentConfirmedEvent` | `PaymentEvent` | Específico sobre o que aconteceu |
| `ProductStockDepletedEvent` | `StockChangedEvent` | Clareza no gatilho |

---

## 3. Agregados e Limites de Contexto

### 3.1 Aggregate Roots Principais

```
┌─────────────────────────────────────────────────────────────┐
│                    ORDER AGGREGATE                          │
│  ┌─────────────┐    ┌──────────────┐                       │
│  │   Order     │────│  OrderItem   │ (Entity)              │
│  │  (Root)     │    │  - ProductId │                       │
│  │             │    │  - Quantity  │                       │
│  │  - Status   │    │  - UnitPrice │                       │
│  │  - Total    │    └──────────────┘                       │
│  │  - Address  │                                           │
│  └─────────────┘                                           │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│                   PRODUCT AGGREGATE                         │
│  ┌─────────────┐    ┌──────────────┐                       │
│  │   Product   │────│  Inventory   │ (Entity)              │
│  │  (Root)     │    │  - Quantity  │                       │
│  │             │    │  - Reserved  │                       │
│  │  - Price    │    └──────────────┘                       │
│  │  - Name     │                                           │
│  └─────────────┘                                           │
└─────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────┐
│                  CUSTOMER AGGREGATE                         │
│  ┌─────────────┐                                            │
│  │  Customer   │                                            │
│  │   (Root)    │                                            │
│  │             │                                            │
│  │  - Name     │                                            │
│  │  - Email    │                                            │
│  └─────────────┘                                            │
└─────────────────────────────────────────────────────────────┘
```

### 3.2 Regras de Consistência entre Agregados

| Regra | Descrição | Implementação |
|-------|-----------|---------------|
| **Referência por ID** | Um agregado NUNCA referencia outro agregado diretamente. Apenas pelo ID. | `OrderItem.ProductId` (Guid), nunca `Product` |
| **Transação única** | Cada agregado é persistido em sua própria transação. | Uma command handler = um aggregate root |
| **Consistência eventual** | Entre agregados, use Domain Events para sincronização. | `OrderCreatedEvent` → reserva estoque |
| **Factory externa** | Agregados complexos usam factories para criação válida. | `OrderFactory.Create()` |

### 3.3 O que cada agregado pode acessar

| Agregado | Pode Ler | Pode Escrever | Não Pode Tocar |
|----------|----------|---------------|----------------|
| `Order` | `ProductId`, `CustomerId` | Seu próprio estado | `Product.Inventory` direto |
| `Product` | Seu próprio estado | `Inventory` | `Order` ou `OrderItem` |
| `Customer` | Seu próprio estado | Seus dados | `Order` direto (usa Query separada) |

---

## 4. Value Objects Padronizados

### 4.1 Lista de Value Objects

| VO | Responsabilidade | Validações Obrigatórias |
|----|------------------|-------------------------|
| `Money` | Valor monetário com moeda | Amount >= 0, Max = 1.000.000.000, 2 casas decimais, Currency válida |
| `Address` | Endereço brasileiro | CEP 8 dígitos, UF 2 chars, Street 3-100, Number 1-10 |
| `CustomerId` | Identidade do cliente | Guid não vazio |
| `ProductId` | Identidade do produto | Guid não vazio |
| `OrderId` | Identidade do pedido | Guid não vazio |
| `Email` | Endereço de e-mail | Formato RFC 5322 |
| `Quantity` | Quantidade inteira positiva | > 0, <= 10000 (limite prático) |
| `Percentage` | Percentual (0-100) | 0 <= value <= 100, 4 casas decimais |

### 4.2 Exemplo de Implementação: Money

```csharp
public sealed record Money(decimal Amount, string Currency = "BRL")
{
    // Regras:
    // 1. Amount nunca negativo
    // 2. Máximo 1 bilhão
    // 3. Sempre 2 casas decimais
    // 4. Moeda padrão BRL
    
    public bool IsZero() => Amount == 0;
    public bool IsPositive() => Amount > 0;
    
    // Operações mantêm invariantes
    public static Money operator +(Money left, Money right) { ... }
    public static Money operator -(Money left, Money right) { ... }
    public static Money operator *(Money money, decimal factor) { ... }
}

public static class MoneyFactory
{
    public static Result<Money> Create(decimal amount, string currency = "BRL")
    {
        if (amount < 0) return Result.Failure<Money>("Money amount cannot be negative.");
        if (amount > MaxValue) return Result.Failure<Money>($"Exceeds {MaxValue:C}.");
        
        var rounded = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        return Result.Success(new Money(rounded, currency));
    }
}
```

### 4.3 Regras de Uso de Value Objects

1. **Nunca usar tipos primitivos no domínio** onde um VO se aplica.
   - ❌ `public decimal Price { get; set; }`
   - ✅ `public Money Price { get; }`

2. **VOs são criados via Factory** que valida as regras.
   - ❌ `new Money(100, "BRL")` direto na entidade
   - ✅ `MoneyFactory.Create(100, "BRL")` ou parâmetro do construtor já validado

3. **VOs são imutáveis** — qualquer mudança cria nova instância.
   - ❌ `address.Street = "Nova Rua"`
   - ✅ `address = address with { Street = "Nova Rua" }`

---

## 5. Eventos de Domínio (Domain Events)

### 5.1 Padrão de Nomeação

```
[AggregateName][AçãoNoPassado]Event
```

### 5.2 Eventos Principais do Domínio

| Evento | Quando é Disparado | Payload Mínimo |
|--------|-------------------|----------------|
| `OrderCreatedEvent` | Pedido criado e persistido | `OrderId`, `CustomerId`, `Total`, `Items[]` |
| `OrderConfirmedEvent` | Pedido confirmado (pagamento aprovado) | `OrderId`, `ConfirmedAt` |
| `OrderCancelledEvent` | Pedido cancelado | `OrderId`, `Reason`, `CancelledAt` |
| `OrderItemAddedEvent` | Item adicionado ao pedido | `OrderId`, `ProductId`, `Quantity`, `UnitPrice` |
| `PaymentInitiatedEvent` | Pagamento iniciado | `PaymentId`, `OrderId`, `Amount` |
| `PaymentConfirmedEvent` | Pagamento confirmado | `PaymentId`, `OrderId`, `TransactionId` |
| `PaymentFailedEvent` | Pagamento recusado/falhou | `PaymentId`, `OrderId`, `FailureReason` |
| `ProductStockReservedEvent` | Estoque reservado para pedido | `ProductId`, `OrderId`, `Quantity` |
| `ProductStockDepletedEvent` | Estoque atingiu zero | `ProductId`, `LastReservedAt` |
| `CustomerRegisteredEvent` | Cliente cadastrado | `CustomerId`, `Email`, `RegisteredAt` |

### 5.3 Boas Práticas

```csharp
// ✅ CORRETO: Evento como fato consumado
public class OrderCreatedEvent : IDomainEvent
{
    public Guid OrderId { get; }
    public Guid CustomerId { get; }
    public Money Total { get; }
    public DateTime OccurredAt { get; } = DateTime.UtcNow;
    
    public OrderCreatedEvent(Guid orderId, Guid customerId, Money total)
    {
        OrderId = orderId;
        CustomerId = customerId;
        Total = total;
    }
}

// ✅ CORRETO: Disparar evento como efeito colateral de mudança de estado
public class Order : AggregateRoot
{
    public Result Confirm()
    {
        if (Status != OrderStatus.Pending)
            return Result.Failure("Only pending orders can be confirmed.");
        
        Status = OrderStatus.Confirmed;
        ConfirmedAt = DateTime.UtcNow;
        
        AddDomainEvent(new OrderConfirmedEvent(Id, ConfirmedAt.Value));
        
        return Result.Success();
    }
}

// ❌ ERRADO: Evento antes da persistência ou sem estado válido
// ❌ ERRADO: Evento com verbo no presente/futuro (OrderCreatingEvent)
// ❌ ERRADO: Evento genérico (OrderChangedEvent)
```

---

## 6. Anti-Patterns Proibidos no Projeto

### 6.1 Tipos Primitivos no Domínio

```csharp
// ❌ PROIBIDO: decimal solto representa preço
public class Product
{
    public decimal Price { get; set; } // SEM CONTEXTO, SEM VALIDAÇÃO
}

// ✅ OBRIGATÓRIO: Money encapsula valor + moeda + regras
public class Product
{
    public Money Price { get; } // IMUTÁVEL, VALIDADO
}
```

### 6.2 Setters Públicos

```csharp
// ❌ PROIBIDO: Estado mutável sem proteção
public class Order
{
    public OrderStatus Status { get; set; }
    public Money Total { get; set; }
}

// ✅ OBRIGATÓRIO: Métodos expressam intenção
public class Order
{
    public OrderStatus Status { get; private set; }
    
    public Result Confirm()
    {
        // Regras de negócio aqui
        Status = OrderStatus.Confirmed;
    }
}
```

### 6.3 Exceções para Fluxo de Negócio

```csharp
// ❌ PROIBIDO: Exception para regra de negócio
public void AddItem(Product product, int quantity)
{
    if (product.Stock < quantity)
        throw new Exception("Insufficient stock"); // EXCEÇÃO COMO FLUXO
}

// ✅ OBRIGATÓRIO: Result Pattern para fluxo esperado
public Result AddItem(ProductId productId, Quantity quantity)
{
    if (!HasStock(quantity))
        return Result.Failure("Insufficient stock.");
    
    // ... lógica
    return Result.Success();
}
```

### 6.4 Agregados Referenciando Outros Agregados

```csharp
// ❌ PROIBIDO: OrderItem carrega Product inteiro
public class OrderItem
{
    public Product Product { get; set; } // ACOPLAMENTO, BLOQUEIO DE DB
}

// ✅ OBRIGATÓRIO: Apenas ID de referência
public class OrderItem
{
    public ProductId ProductId { get; } // DESACOPLADO
    public string ProductName { get; }  // Denormalização controlada
    public Money UnitPrice { get; }     // Snapshot do preço no momento
}
```

### 6.5 Strings para IDs

```csharp
// ❌ PROIBIDO: Guid ou string solta
public class Order
{
    public Guid CustomerId { get; set; } // QUAL GUID? DE QUEM?
}

// ✅ OBRIGATÓRIO: Tipificação forte
public class Order
{
    public CustomerId CustomerId { get; } // INTENÇÃO CLARA
}
```

### 6.6 Queries com Efeito Colateral

```csharp
// ❌ PROIBIDO: Query que modifica estado
public class GetOrderQuery : IRequest<Order>
{
    // Handlers de query NÃO podem chamar SaveChanges()
}

// ✅ OBRIGATÓRIO: Query é só leitura
public class GetOrderQueryHandler : IRequestHandler<GetOrderQuery, OrderDto>
{
    public async Task<OrderDto> Handle(...) 
    {
        // Apenas leitura, sem SaveChanges()
    }
}
```

---

## 7. Exemplos Práticos

### 7.1 Criando um Pedido (Fluxo Completo)

```csharp
// ✅ CORRETO: Command expressa intenção
public sealed record CreateOrderCommand(
    Guid CustomerId,
    Address ShippingAddress,
    List<OrderItemRequest> Items
) : IRequest<Result<Guid>>;

public sealed record OrderItemRequest(
    Guid ProductId,
    int Quantity
);

// Handler usa Result Pattern, não exceções
public class CreateOrderCommandHandler : IRequestHandler<CreateOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOrderCommand request, CancellationToken ct)
    {
        // 1. Validar existência do cliente (via Query separada)
        var customerExists = await _customerService.ExistsAsync(request.CustomerId, ct);
        if (!customerExists)
            return Result.Failure<Guid>("Customer not found.");
        
        // 2. Verificar estoque de cada item
        foreach (var item in request.Items)
        {
            var stock = await _inventoryService.GetAvailableStockAsync(item.ProductId, ct);
            if (stock < item.Quantity)
                return Result.Failure<Guid>($"Product {item.ProductId} has insufficient stock.");
        }
        
        // 3. Criar agregado Order
        var order = Order.Create(request.CustomerId, request.ShippingAddress);
        
        // 4. Adicionar itens
        foreach (var item in request.Items)
        {
            var product = await _productService.GetByIdAsync(item.ProductId, ct);
            order.AddItem(product.Id, product.Name, product.Price, item.Quantity);
        }
        
        // 5. Calcular total
        order.CalculateTotal();
        
        // 6. Persistir (Unit of Work)
        await _orderRepository.AddAsync(order, ct);
        await _unitOfWork.CommitAsync(ct);
        
        // 7. Publicar eventos (após persistência)
        await _eventPublisher.PublishAsync(order.DomainEvents, ct);
        
        return Result.Success(order.Id);
    }
}
```

### 7.2 Entity Order (Implementação Completa)

```csharp
public sealed class Order : AggregateRoot
{
    public Guid CustomerId { get; private set; }
    public OrderStatus Status { get; private set; }
    public Money Total { get; private set; }
    public Address ShippingAddress { get; private set; }
    public DateTime? ConfirmedAt { get; private set; }
    
    private readonly List<OrderItem> _items = new();
    public IReadOnlyList<OrderItem> Items => _items.AsReadOnly();
    
    // Construtor privado — factory method controla criação
    private Order() { }
    
    public static Order Create(Guid customerId, Address shippingAddress)
    {
        var order = new Order
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            ShippingAddress = shippingAddress,
            Status = OrderStatus.Pending,
            Total = MoneyFactory.Create(0).Value,
            CreatedAt = DateTime.UtcNow
        };
        
        order.AddDomainEvent(new OrderCreatedEvent(order.Id, customerId, order.Total));
        
        return order;
    }
    
    public Result AddItem(Guid productId, string productName, Money unitPrice, int quantity)
    {
        if (Status != OrderStatus.Pending)
            return Result.Failure("Only pending orders can be modified.");
        
        if (quantity <= 0)
            return Result.Failure("Quantity must be positive.");
        
        var existingItem = _items.FirstOrDefault(i => i.ProductId == productId);
        
        if (existingItem != null)
        {
            existingItem.IncreaseQuantity(quantity);
        }
        else
        {
            var item = new OrderItem(Id, productId, productName, unitPrice, quantity);
            _items.Add(item);
            AddDomainEvent(new OrderItemAddedEvent(Id, productId, quantity, unitPrice));
        }
        
        CalculateTotal();
        return Result.Success();
    }
    
    public void CalculateTotal()
    {
        Total = _items.Sum(i => i.Subtotal);
    }
    
    public Result Confirm()
    {
        if (Status != OrderStatus.Pending)
            return Result.Failure("Only pending orders can be confirmed.");
        
        if (_items.Count == 0)
            return Result.Failure("Cannot confirm order without items.");
        
        Status = OrderStatus.Confirmed;
        ConfirmedAt = DateTime.UtcNow;
        
        AddDomainEvent(new OrderConfirmedEvent(Id, ConfirmedAt.Value));
        
        return Result.Success();
    }
    
    public Result Cancel(string reason)
    {
        if (Status != OrderStatus.Pending && Status != OrderStatus.Confirmed)
            return Result.Failure($"Cannot cancel order with status {Status}.");
        
        Status = OrderStatus.Cancelled;
        
        AddDomainEvent(new OrderCancelledEvent(Id, reason, DateTime.UtcNow));
        
        return Result.Success();
    }
}
```

### 7.3 OrderItem (Entity dentro do Agregado)

```csharp
public sealed class OrderItem : Entity
{
    public Guid OrderId { get; private set; }
    public Guid ProductId { get; private set; }
    public string ProductName { get; private set; } // Snapshot
    public Money UnitPrice { get; private set; }    // Snapshot do preço
    public int Quantity { get; private set; }
    
    public Money Subtotal => UnitPrice * Quantity;
    
    // Construtor privado
    private OrderItem() { }
    
    internal OrderItem(Guid orderId, Guid productId, string productName, Money unitPrice, int quantity)
    {
        OrderId = orderId;
        ProductId = productId;
        ProductName = productName;
        UnitPrice = unitPrice;
        Quantity = quantity;
    }
    
    internal void IncreaseQuantity(int amount)
    {
        Quantity += amount;
    }
}
```

### 7.4 Exemplo ERRADO (Anti-Pattern)

```csharp
// ❌ ISSO NÃO EXISTE NO NOSSO CÓDIGO:

public class Order
{
    public Guid Id { get; set; }                    // SEM tipificação forte
    public decimal Total { get; set; }              // SEM Money VO
    public string Status { get; set; }              // STRING em vez de enum
    public List<Product> Products { get; set; }     // REFERÊNCIA DIRETA a outro agregado!
    
    public void AddProduct(Product product)         // SETTER IMPLÍCITO, SEM REGRAS
    {
        Products.Add(product);                      // SEM VALIDAÇÃO DE ESTOQUE
        Total += product.Price;                     // SEM OPERAÇÃO DE MONEY
    }
}

// Handler usando exceção para fluxo:
public class CreateOrderHandler
{
    public async Task Handle(CreateOrder cmd)
    {
        var order = new Order();                    // CRIAÇÃO SEM FACTORY
        order.Total = cmd.Total;                    // ATRIBUIÇÃO DIRETA
        
        if (cmd.Items.Count == 0)
            throw new Exception("Order must have items"); // EXCEÇÃO COMO FLUXO
        
        _context.Orders.Add(order);
        await _context.SaveChangesAsync();          // SEM UNIT OF WORK EXPLÍCITO
    }
}
```

---

## 8. Resumo de Princípios

| Princípio | Como Aplicar |
|-----------|--------------|
| **Domínio Rico** | Entidades com comportamento, não apenas dados |
| **Imutabilidade** | Value Objects são `sealed record`, sem setters |
| **Tipificação Forte** | IDs como `CustomerId`, não `Guid` solto |
| **Result Pattern** | `Result<T>` para fluxo, exceção só para erro técnico |
| **Agregados Isolados** | Referências por ID apenas, eventos para comunicação |
| **CQRS Estrito** | Command (escrita) ≠ Query (leitura), handlers separados |
| **Eventos como Fatos** | Passado, específicos, publicados após persistência |

---

## 9. Onboarding de Novos Desenvolvedores

### Checklist de Entendimento

1. [ ] Entende diferença entre Entity e Value Object?
2. [ ] Sabe quando usar `Result<T>` vs exceção?
3. [ ] Consegue identificar Aggregate Root em um diagrama?
4. [ ] Sabe nomear Commands, Queries e Events corretamente?
5. [ ] Entende por que `Order` não pode referenciar `Product` diretamente?

### Leitura Obrigatória

- [ ] Domain-Driven Design Distilled (Vaughn Vernon) — Capítulos 3, 5, 6
- [ ] Implementing Domain-Driven Design (Vaughn Vernon) — Capítulo sobre Value Objects
- [ ] Clean Architecture (Robert C. Martin) — Parte sobre boundaries

---

*Documento gerado como parte da fundação do NexusCommerce. Atualizar a cada nova descoberta de domínio.*
