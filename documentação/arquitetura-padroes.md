# 🏗️ Arquitetura e Padrões - NexusCommerce

> **Propósito:** Documentar decisões arquiteturais, padrões de projeto e convenções de implementação.
> **Público:** Desenvolvedores do projeto.
> **Versão:** 1.0

---

## 1. Visão Geral da Arquitetura

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                              API Layer                                       │
│  ┌─────────────────────────────────────────────────────────────────────┐    │
│  │  Minimal APIs / Controllers                                         │    │
│  │  - Endpoint Mapping                                                 │    │
│  │  - Request Validation                                               │    │
│  │  - Response Formatting                                              │    │
│  └─────────────────────────────────────────────────────────────────────┘    │
└─────────────────────────────────────────────────────────────────────────────┘
                                      │
                                      ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│                           Application Layer                                  │
│  ┌──────────────────────┐    ┌──────────────────────┐                       │
│  │   Commands (Write)   │    │    Queries (Read)    │                       │
│  │  - CreateOrder       │    │  - GetOrderById      │                       │
│  │  - ConfirmPayment    │    │  - GetCustomerOrders │                       │
│  │  - AddItem           │    │  - GetProductList    │                       │
│  └──────────────────────┘    └──────────────────────┘                       │
│  ┌─────────────────────────────────────────────────────────────────────┐    │
│  │                    Handlers (MediatR)                               │    │
│  │  - Orquestram fluxo de uso                                          │    │
│  │  - Aplicam regras de aplicação                                      │    │
│  │  - Disparam Domain Events                                           │    │
│  └─────────────────────────────────────────────────────────────────────┘    │
└─────────────────────────────────────────────────────────────────────────────┘
                                      │
                    ┌─────────────────┴─────────────────┐
                    ▼                                   ▼
┌──────────────────────────────────────┐  ┌──────────────────────────────────┐
│         Domain Layer (Core)          │  │      Infrastructure Layer        │
│  ┌────────────────────────────────┐  │  │  ┌────────────────────────────┐  │
│  │  Aggregate Roots               │  │  │  │  EF Core (PostgreSQL)      │  │
│  │  - Order                       │  │  │  │  - Write Side              │  │
│  │  - Product                     │  │  │  │  - Unit of Work            │  │
│  │  - Customer                    │  │  │  └────────────────────────────┘  │
│  ├────────────────────────────────┤  │  │  ┌────────────────────────────┐  │
│  │  Value Objects                 │  │  │  │  MongoDB                   │  │
│  │  - Money                       │  │  │  │  - Read Side               │  │
│  │  - Address                     │  │  │  │  - Projections             │  │
│  │  - Quantity                    │  │  │  └────────────────────────────┘  │
│  ├────────────────────────────────┤  │  │  ┌────────────────────────────┐  │
│  │  Domain Events                 │  │  │  │  AWS SQS/SNS               │  │
│  │  - OrderCreatedEvent           │  │  │  │  - Message Queue           │  │
│  │  - ProductStockDepletedEvent   │  │  │  │  - Event Bus               │  │
│  ├────────────────────────────────┤  │  │  └────────────────────────────┘  │
│  │  Repository Interfaces         │  │  │  ┌────────────────────────────┐  │
│  └────────────────────────────────┘  │  │  │  Repositories Impl         │  │
│                                      │  │  └────────────────────────────┘  │
└──────────────────────────────────────┘  └──────────────────────────────────┘
```

---

## 2. Camadas da Arquitetura

### 2.1 Domain Layer (`NexusCommerce.Domain`)

**Responsabilidade:** Conter toda a lógica de negócio e regras da aplicação.

**O que vive aqui:**
- Aggregate Roots (`Order`, `Product`, `Customer`)
- Entities (`OrderItem`, `Inventory`)
- Value Objects (`Money`, `Address`, `Quantity`, `Email`)
- Domain Events
- Repository Interfaces
- Domain Services (quando necessário)

**Regras:**
- ❌ NÃO pode depender de nenhuma outra camada
- ❌ NÃO pode ter dependências externas (frameworks, ORM, etc.)
- ✅ DEVE ser completamente testável em isolamento

### 2.2 Application Layer (`NexusCommerce.Application`)

**Responsabilidade:** Orquestrar fluxos de uso da aplicação.

**O que vive aqui:**
- Commands (Write side do CQRS)
- Queries (Read side do CQRS)
- Handlers (implementações MediatR)
- DTOs de saída
- Mapeamentos (Domain → DTO)

**Regras:**
- ✅ PODE depender do Domain
- ❌ NÃO pode depender de Infrastructure ou API
- ✅ DEVE usar Result Pattern para retorno

### 2.3 Infrastructure Layer (`NexusCommerce.Infrastructure`)

**Responsabilidade:** Implementar interfaces definidas no Domain e conectar com sistemas externos.

**O que vive aqui:**
- DbContext (EF Core)
- Implementações de Repositórios
- Configuração do MongoDB
- AWS SQS/SNS Client
- Event Publishers

**Regras:**
- ✅ PODE depender do Domain e Application
- ❌ NÃO pode ser referenciado pelo Domain
- ✅ DEVE seguir interfaces definidas no Domain

### 2.4 API Layer (`NexusCommerce.Api`)

**Responsabilidade:** Expor endpoints e configurar a aplicação.

**O que vive aqui:**
- Minimal APIs ou Controllers
- Request/Response DTOs
- Middlewares
- Configuração de DI (IoC Container)

**Regras:**
- ✅ PODE depender de todas as camadas
- ✅ DEVE ser o ponto de entrada único

---

## 3. Padrões de Projeto

### 3.1 Repository Pattern

```csharp
// Interface no Domain
public interface IRepository<T> where T : AggregateRoot
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(T entity, CancellationToken ct = default);
    void Update(T entity);
    void Remove(T entity);
}

// Implementação específica no Infrastructure
public interface IOrderRepository : IRepository<Order>
{
    Task<Order?> GetWithItemsAsync(Guid id, CancellationToken ct = default);
    Task<IEnumerable<Order>> GetByCustomerAsync(Guid customerId, CancellationToken ct = default);
}

// Uso no Handler
public class CreateOrderHandler
{
    private readonly IOrderRepository _orderRepository;
    
    public async Task<Result<Guid>> Handle(CreateOrderCommand cmd, CancellationToken ct)
    {
        var order = Order.Create(cmd.CustomerId, cmd.Address);
        await _orderRepository.AddAsync(order, ct);
        return Result.Success(order.Id);
    }
}
```

### 3.2 Unit of Work

```csharp
public interface IUnitOfWork : IDisposable
{
    Task<bool> CommitAsync(CancellationToken ct = default);
}

// Implementação com EF Core
public class EfUnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    
    public async Task<bool> CommitAsync(CancellationToken ct)
    {
        return await _context.SaveChangesAsync(ct) > 0;
    }
}

// Uso com transação
public class OrderCommandHandler
{
    public async Task<Result> Handle(ConfirmOrderCommand cmd, CancellationToken ct)
    {
        var order = await _orderRepository.GetByIdAsync(cmd.OrderId, ct);
        order.Confirm();
        
        await _unitOfWork.CommitAsync(ct);
        await _eventPublisher.PublishAsync(order.DomainEvents, ct);
        
        return Result.Success();
    }
}
```

### 3.3 Mediator Pattern (MediatR)

```csharp
// Command
public sealed record CreateOrderCommand(
    Guid CustomerId,
    Address ShippingAddress,
    List<OrderItemRequest> Items
) : IRequest<Result<Guid>>;

// Handler
public class CreateOrderHandler : IRequestHandler<CreateOrderCommand, Result<Guid>>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IEventPublisher _eventPublisher;
    
    public async Task<Result<Guid>> Handle(CreateOrderCommand cmd, CancellationToken ct)
    {
        // Lógica...
    }
}

// Pipeline Behavior (para logging, validação, etc.)
public class LoggingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        _logger.LogInformation("Handling {RequestName}", typeof(TRequest).Name);
        return await next();
    }
}
```

### 3.4 Result Pattern

```csharp
// Sem exceções para fluxo de negócio
public class Order
{
    public Result Confirm()
    {
        if (Status != OrderStatus.Pending)
            return Result.Failure("Only pending orders can be confirmed.");
        
        Status = OrderStatus.Confirmed;
        return Result.Success();
    }
    
    public Result Cancel(string reason)
    {
        if (Status is not (OrderStatus.Pending or OrderStatus.Confirmed))
            return Result.Failure($"Cannot cancel order with status {Status}.");
        
        Status = OrderStatus.Cancelled;
        return Result.Success();
    }
}

// Handlers retornam Result
public class CreateOrderHandler : IRequestHandler<CreateOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOrderCommand cmd, CancellationToken ct)
    {
        var customerExists = await _customerService.ExistsAsync(cmd.CustomerId, ct);
        if (!customerExists)
            return Result.Failure<Guid>("Customer not found.");
        
        // ... lógica
        
        return Result.Success(order.Id);
    }
}
```

### 3.5 Domain Events

```csharp
// Evento definido
public sealed record OrderCreatedEvent(Guid OrderId, Guid CustomerId, Money Total) : DomainEvent;

// Disparado na entidade
public class Order : AggregateRoot
{
    public static Order Create(CustomerId customerId, Address shippingAddress)
    {
        var order = new Order { /* ... */ };
        order.AddDomainEvent(new OrderCreatedEvent(order.Id, customerId.Value, order.Total));
        return order;
    }
}

// Publicado após persistência
public class EfUnitOfWork : IUnitOfWork
{
    public async Task<bool> CommitAsync(CancellationToken ct)
    {
        var events = _context.GetDomainEvents();
        await _eventPublisher.PublishAsync(events, ct);
        return await _context.SaveChangesAsync(ct) > 0;
    }
}
```

---

## 4. CQRS (Command Query Responsibility Segregation)

### 4.1 Commands (Write Side)

```csharp
// Command
public sealed record CreateOrderCommand(
    Guid CustomerId,
    Address ShippingAddress,
    List<OrderItemRequest> Items
) : IRequest<Result<Guid>>;

// Handler
public class CreateOrderHandler : IRequestHandler<CreateOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateOrderCommand cmd, CancellationToken ct)
    {
        // 1. Validar regras de negócio
        // 2. Criar/Modificar agregado
        // 3. Persistir
        // 4. Publicar eventos
    }
}
```

### 4.2 Queries (Read Side)

```csharp
// Query
public sealed record GetOrderByIdQuery(Guid OrderId) : IRequest<OrderDto>;

// DTO de saída
public sealed record OrderDto(
    Guid Id,
    Guid CustomerId,
    string CustomerName,
    OrderStatus Status,
    decimal Total,
    string Currency,
    DateTime CreatedAt,
    List<OrderItemDto> Items
);

// Handler (apenas leitura, SEM SaveChanges)
public class GetOrderByIdHandler : IRequestHandler<GetOrderByIdQuery, OrderDto>
{
    public async Task<OrderDto> Handle(GetOrderByIdQuery query, CancellationToken ct)
    {
        // Ler de MongoDB ou PostgreSQL (somente SELECT)
        // SEM modificação de estado
        // SEM Domain Events
    }
}
```

### 4.3 Diferenças entre Command e Query

| Aspecto | Command | Query |
|---------|---------|-------|
| **Retorno** | `Result<T>` ou `Result` | `Dto` ou `List<Dto>` |
| **Efeito** | Modifica estado | Apenas leitura |
| **Events** | Publica Domain Events | Nunca publica |
| **Banco** | PostgreSQL (Write) | MongoDB (Read) |
| **Exceção** | Result.Failure | Null ou NotFoundException |

---

## 5. Event-Driven Architecture

### 5.1 Fluxo de Eventos

```
┌─────────────┐      ┌─────────────┐      ┌─────────────┐
│   Command   │─────▶│  Aggregate  │─────▶│ DomainEvent │
│   Handler   │      │   (Root)    │      │             │
└─────────────┘      └─────────────┘      └─────────────┘
                                                  │
                                                  ▼
                                         ┌─────────────┐
                                         │ Event Bus   │
                                         │ (SQS/SNS)   │
                                         └─────────────┘
                                                  │
                    ┌─────────────────────────────┼─────────────────────────────┐
                    ▼                             ▼                             ▼
           ┌─────────────┐              ┌─────────────┐              ┌─────────────┐
           │  Inventory  │              │  Payment    │              │  Shipping   │
           │   Service   │              │   Service   │              │   Service   │
           └─────────────┘              └─────────────┘              └─────────────┘
```

### 5.2 Tipos de Eventos

| Tipo | Escopo | Serialização | Garantia |
|------|--------|--------------|----------|
| **Domain Event** | Mesmo bounded context | Em memória (até publish) | Best effort |
| **Integration Event** | Entre bounded contexts | JSON (SQS/SNS) | At-least-once |

### 5.3 Boas Práticas

```csharp
// ✅ CORRETO: Evento como fato consumado
public sealed record OrderConfirmedEvent(Guid OrderId, DateTime ConfirmedAt) : DomainEvent;

// ✅ CORRETO: Publicar após persistência
await _unitOfWork.CommitAsync(ct);
await _eventPublisher.PublishAsync(domainEvents, ct);

// ❌ ERRADO: Publicar antes de persistir
await _eventPublisher.PublishAsync(domainEvents, ct);
await _unitOfWork.CommitAsync(ct);

// ❌ ERRADO: Evento com verbo no presente/futuro
public sealed record OrderConfirmingEvent : DomainEvent; // NÃO!
```

---

## 6. Value Objects - Guia de Uso

### 6.1 Criando e Usando VOs

```csharp
// Money
var moneyResult = MoneyFactory.Create(100.50m, "BRL");
if (moneyResult.IsFailure)
    return Result.Failure(moneyResult.Error);

var money = moneyResult.Value;
var total = money + money; // Operações seguras

// Address
var addressResult = Address.Create(
    "Rua Augusta",
    "100",
    "Consolação",
    "São Paulo",
    "SP",
    "01305000"
);

// Quantity
var qtyResult = Quantity.Create(10);
if (qtyResult.IsSuccess)
    var qty = qtyResult.Value;

// Email
var emailResult = Email.Create("cliente@email.com");

// Percentage
var discountResult = Percentage.Create(15); // 15%
var discountValue = discountResult.Value * money; // Aplicar desconto
```

### 6.2 VOs em Entidades

```csharp
public sealed class Product : AggregateRoot
{
    // ✅ CORRETO: VO como propriedade
    public Money Price { get; private set; }
    public Address WarehouseLocation { get; private set; }
    
    // ❌ ERRADO: Tipo primitivo
    public decimal Price { get; set; }
    public string WarehouseAddress { get; set; }
}
```

---

## 7. Testes

### 7.1 Testes de Domínio

```csharp
public class OrderTests
{
    [Fact]
    public void CreateOrder_ShouldRaiseOrderCreatedEvent()
    {
        // Arrange
        var customerId = CustomerId.New();
        var address = Address.Create(/* ... */).Value;
        
        // Act
        var order = Order.Create(customerId, address);
        
        // Assert
        order.DomainEvents.Should().HaveCount(1);
        order.DomainEvents.First().Should().BeOfType<OrderCreatedEvent>();
    }
    
    [Fact]
    public void ConfirmOrder_WhenAlreadyConfirmed_ShouldReturnFailure()
    {
        // Arrange
        var order = CreatePendingOrder();
        order.Confirm(); // Primeiro confirma
        
        // Act
        var result = order.Confirm(); // Tenta confirmar de novo
        
        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Only pending orders can be confirmed.");
    }
}
```

### 7.2 Testes de Application

```csharp
public class CreateOrderHandlerTests
{
    [Fact]
    public async Task Handle_WhenCustomerNotFound_ShouldReturnFailure()
    {
        // Arrange
        var customerService = Substitute.For<ICustomerService>();
        customerService.ExistsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(false);
        
        var handler = new CreateOrderHandler(customerService, /* ... */);
        var command = new CreateOrderCommand(Guid.NewGuid(), /* ... */);
        
        // Act
        var result = await handler.Handle(command, CancellationToken.None);
        
        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be("Customer not found.");
    }
}
```

---

## 8. Checklist de Implementação

### Para nova funcionalidade:

- [ ] Domain: Entities/Value Objects criados
- [ ] Domain: Regras de negócio implementadas
- [ ] Domain: Events definidos
- [ ] Application: Command/Query criados
- [ ] Application: Handler implementado
- [ ] Infrastructure: Repository (se necessário)
- [ ] API: Endpoint mapeado
- [ ] Testes: Domínio coberto
- [ ] Testes: Application coberto

---

*Documento complementar à Linguagem Ubíqua. Manter atualizado com novas descobertas.*
