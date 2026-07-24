# 🧭 Design Estratégico DDD — NexusCommerce

> **Tipo:** Memória de Implementação — Camada Estratégica
> **Escopo:** Core Domain, Subdomínios, Bounded Contexts, Context Map, Linguagem Ubíqua, Invariantes
> **Precede:** Design Tático (Entities, VOs, Handlers já iniciados na Task 1)
> **Versão:** 1.0

---

## 1. Domínio e Subdomínios

Classificação baseada no critério de **vantagem competitiva vs. necessidade operacional**, usando Amazon e Mercado Livre como referência de complexidade de mercado (marketplace, logística própria, precificação dinâmica, confiança entre partes).

### 1.1 Core Domain (Diferencial Competitivo)

| Subdomínio | Por que é Core |
|---|---|
| **Vendas & Checkout (Order Management)** | É onde a receita é capturada ou perdida. Latência, taxa de abandono de carrinho e confiabilidade na reserva de estoque afetam diretamente o GMV. Não existe solução de prateleira que resolva isso do jeito que o negócio precisa — é aqui que a complexidade de domínio (orquestração de Order + Payment + Inventory) realmente mora. |
| **Precificação & Promoções (Pricing & Promotions)** | Preço dinâmico, cupons, flash sales e regras de campanha são armas de guerra comercial (Buy Box da Amazon, ofertas relâmpago do Mercado Livre). Um motor genérico de desconto não sustenta estratégias agressivas de pricing. |
| **Busca & Personalização (Search & Recommendation)** | "Quem comprou isso também comprou" e ranqueamento de relevância são o que retêm o usuário na plataforma. A infraestrutura de busca (Elasticsearch) é genérica; o **algoritmo de relevância e personalização** é o ativo estratégico. |

> **Nota de projeto:** Search & Recommendation não possui Aggregate Root próprio (é majoritariamente read-model), mas entra no Core Domain porque a *lógica de ranqueamento* é onde o investimento de engenharia deve ser maior — mesmo sem "aggregate" tático associado.

### 1.2 Subdomínios de Suporte (Supporting)

| Subdomínio | Justificativa |
|---|---|
| **Catálogo (Catalog)** | Necessário e não-trivial (categorização, atributos variáveis por categoria), mas não é o que faz o cliente escolher a plataforma — é *tabela stakes*. Precisa ser bem construído, não reinventado. |
| **Estoque (Inventory)** | Reserva/baixa de estoque tem regras de concorrência reais (overselling é um problema sério), então merece código próprio — mas não diferencia a empresa perante o concorrente. |
| **Logística & Fulfillment (Shipping)** | Para a Amazon isso virou Core (eles construíram a própria malha logística como vantagem). Para o NexusCommerce, tratamos como Supporting: integra transportadoras terceiras via ACL, mas a orquestração de status de entrega é modelada internamente. |
| **Reputação & Avaliações (Reviews/Trust)** | Central para marketplaces como o Mercado Livre (confiança entre vendedor/comprador substitui a "loja física"). Aqui entra como Supporting porque o NexusCommerce não opera (ainda) como marketplace multi-vendedor — se isso mudar no roadmap, este subdomínio deve ser promovido a Core. |
| **Atendimento ao Cliente & Pós-venda (Returns/Support)** | Necessário para reter cliente, mas replicável com processos padrão de mercado. |

### 1.3 Subdomínios Genéricos (Generic)

| Subdomínio | Justificativa |
|---|---|
| **Identidade & Acesso (IAM)** | Autenticação/autorização é problema resolvido pelo mercado (Auth0, Keycloak, Cognito). Não construir do zero. |
| **Processamento de Pagamento (Payment Gateway Integration)** | A *liquidação financeira em si* (tokenização de cartão, PCI compliance, antifraude) é terceirizada (PSPs como Stripe, PagSeguro, Mercado Pago). Note a diferença: o **Aggregate `Payment`** dentro do nosso domínio é Supporting (orquestra o estado da transação para o Order); o gateway por trás dele é Generic. |
| **Notificações (Email/SMS/Push)** | Commodity — SES, Twilio, SNS resolvem isso. |
| **Observabilidade, Billing/Nota Fiscal, Infra de Busca (cluster ops)** | Compliance e infraestrutura — não diferenciam o produto, apenas precisam funcionar. |

---

## 2. Bounded Contexts

| Bounded Context | Aggregate Root Principal | Classificação | Responsabilidade |
|---|---|---|---|
| **Sales (Vendas/Pedidos)** | `Order` | Core | Ciclo de vida do pedido: criação, confirmação, cancelamento. Contém `OrderItem` como Entity interna. |
| **ShoppingCart (Carrinho)** | `Cart` | Core (extensão de Sales) | Estado temporário pré-pedido; convertido em `Order` no checkout. Vida curta, geralmente cache/TTL. |
| **Pricing (Precificação)** | `PricingRule` / `Promotion` | Core | Calcula preço final, aplica cupons e campanhas. Fornece preço "congelado" (snapshot) para o `OrderItem`. |
| **Catalog (Catálogo)** | `Product` | Supporting | Dados de produto, categorização, atributos. Contém `Inventory` como Entity interna (conforme decisão já registrada no contexto técnico). |
| **Search (Busca/Recomendação)** | *(sem AR — read model)* | Core | Projeções desnormalizadas de `Product` + sinais de comportamento para ranqueamento e recomendação. |
| **Identity (Identidade)** | `Customer` (parte de perfil/autenticação) | Generic | Cadastro, autenticação, dados de perfil. |
| **CRM/Customer Profile** | `Customer` | Supporting | Histórico, preferências, dados usados por Sales via Query (nunca referência direta). |
| **Payment (Pagamento)** | `Payment` | Supporting (com dependência Generic externa) | Orquestra estado da transação (`Initiated`, `Confirmed`, `Failed`) e integra com o PSP via Anti-Corruption Layer. |
| **Shipping/Logistics (Logística)** | `Shipment` | Supporting | Orquestra rastreamento e status de entrega; integra transportadoras via ACL. |
| **Notifications (Notificações)** | *(sem AR — stateless)* | Generic | Consome eventos de todos os contextos e dispara comunicação ao cliente. |

**Regra estrutural:** cada Bounded Context acima corresponde, no tático, a um possível *módulo/projeto* dentro da Clean Architecture já definida (`Domain`, `Application`, `Infrastructure`, `API`), evitando que tudo vire uma única "Grande Bola de Lama" dentro de `NexusCommerce.Domain`.

---

## 3. Mapa de Contexto (Context Map)

```
                         ┌───────────────────┐
                         │      Identity      │  (Generic / Upstream — Shared Kernel de CustomerId)
                         └─────────┬──────────┘
                                   │ OHS + PL (CustomerId, claims)
                                   ▼
        ┌──────────────────────────────────────────────────────┐
        │                     CRM / Customer                    │  (Supporting)
        └───────────────────────┬────────────────────────────────┘
                                 │ Customer/Supplier (Query, sem eventos)
                                 ▼
┌───────────┐   OHS+PL   ┌───────────────┐  Customer/Supplier  ┌────────────┐
│  Catalog   │──────────▶│  ShoppingCart  │────────────────────▶│   Sales    │◀── (Core, downstream de quase tudo)
│(Supporting)│  (Product │   (Core)       │   (converte em Order)│  (Order)   │
└─────┬──────┘   snapshot)└───────────────┘                      └─────┬──────┘
      │                                                                │
      │ OHS+PL (preço calculado)                                       │ Customer/Supplier
      ▼                                                                ▼
┌───────────┐                                                   ┌────────────┐
│  Pricing   │──────────────────────────────────────────────────▶│  Payment   │
│  (Core)    │            OHS+PL (preço final por item)          │(Supporting)│
└───────────┘                                                   └─────┬──────┘
                                                                        │ ACL
                                                                        ▼
                                                                ┌───────────────┐
                                                                │  PSP externo   │ (Generic/Conformista)
                                                                └───────────────┘

Sales ──── Integration Event (OrderCreatedEvent) ───▶ Search (Conformista, atualiza projeção)
Sales ──── Integration Event (OrderConfirmedEvent) ──▶ Shipping (Customer/Supplier, inicia fulfillment)
Todos os contextos ── Integration Events ──▶ Notifications (Conformista puro — nunca dita contrato)
```

### 3.1 Relações e Padrões Aplicados

| Relação | Padrão | Explicação |
|---|---|---|
| **Identity → CRM/Customer** | *Open Host Service (OHS) + Published Language (PL)* | Identity expõe um contrato estável (`CustomerId`, claims) que qualquer contexto consome sem acoplamento ao esquema interno de auth. |
| **Catalog → ShoppingCart / Sales** | *OHS + PL* | Catalog publica snapshot de produto (nome, preço-base, disponibilidade) via evento ou query; `Sales` nunca lê o Aggregate `Product` diretamente — copia (`ProductId`, `ProductName`, `UnitPrice`) no momento da compra. |
| **Pricing → Sales** | *OHS + PL* | Pricing calcula o valor final (com desconto aplicado) e entrega como Value Object `Money` já resolvido — Sales não reimplementa regra de desconto. |
| **Sales → Payment** | *Customer/Supplier* | Sales é o cliente (downstream) que dita o que precisa (iniciar cobrança de X valor para o Order Y); Payment atende ao contrato combinado. |
| **Payment → PSP externo** | *Anti-Corruption Layer (ACL) + Conformista parcial* | O modelo de domínio de `Payment` não deve vazar tipos/formatos do gateway terceiro. Uma camada de tradução isola o payload do PSP do modelo `Payment` interno. |
| **Sales → Search** | *Conformista* | Search consome os eventos de `Sales`/`Catalog` como estão publicados, sem exigir mudança de contrato — ela se adapta ao upstream. |
| **Sales → Shipping** | *Customer/Supplier* | Sales dispara a necessidade de envio; Shipping tem voz para negociar payload mínimo necessário (endereço, itens, peso). |
| **Todos → Notifications** | *Conformista puro* | Notifications nunca influencia o formato dos eventos; apenas assina e traduz internamente para o canal de comunicação. |

### 3.2 Forma de Comunicação

- **Dentro do mesmo Bounded Context:** chamada direta em memória (ex: `Order` chamando métodos de `OrderItem`), transação única, consistência imediata.
- **Entre Bounded Contexts:** **exclusivamente via eventos assíncronos** (Domain Event → Integration Event, publicado via AWS SNS/SQS após o commit), garantindo **consistência eventual** e baixo acoplamento — nunca chamada síncrona direta a um repositório de outro contexto.
- **Exceção controlada:** leituras de dados de outro contexto para validação (ex: `Sales` verificando se `CustomerId` existe) são feitas via **Query dedicada** (porta/interface no Domain, implementada na Infrastructure), nunca acessando o Aggregate do outro contexto diretamente.

---

## 4. Linguagem Ubíqua e Glossário

> A tabela completa de termos de negócio (Produto, Pedido, Item do Pedido, Preço, Estoque, Endereço, Cliente, Pagamento) e as regras detalhadas de nomenclatura de Commands/Queries/Events já estão formalizadas em `linguagem-ubiqua.md` e permanecem válidas e vinculantes. Esta seção acrescenta o vocabulário **estratégico** que passa a fazer parte da Linguagem Ubíqua do time a partir deste documento.

| Termo Estratégico | Definição no Projeto |
|---|---|
| **Core Domain** | Subdomínio onde investimos os melhores engenheiros e mais tempo de design — é a vantagem competitiva do NexusCommerce (Vendas, Precificação, Busca/Personalização). |
| **Subdomínio de Suporte** | Necessário para o negócio funcionar, mas não é onde competimos (Catálogo, Estoque, Logística, Reputação). |
| **Subdomínio Genérico** | Problema já resolvido pelo mercado — compramos/integramos, não construímos (Identidade, Gateway de Pagamento, Notificações). |
| **Bounded Context** | Fronteira explícita onde um modelo de domínio é válido e consistente; fora dela, o mesmo termo pode significar outra coisa. |
| **Context Map** | Documento vivo que descreve como os Bounded Contexts se relacionam (upstream/downstream) e por qual padrão. |
| **Upstream / Downstream** | Upstream é o contexto que dita o contrato; Downstream é o que consome e se adapta a ele. |
| **Open Host Service (OHS)** | Contexto upstream que expõe um contrato público estável e bem documentado para múltiplos consumidores. |
| **Published Language (PL)** | Formato de dados compartilhado e versionado (normalmente o payload do evento de integração) usado na comunicação entre contextos. |
| **Anti-Corruption Layer (ACL)** | Camada de tradução que isola o modelo de domínio interno de modelos externos (ex: payload do gateway de pagamento). |
| **Conformista** | Contexto downstream que aceita o modelo do upstream sem negociar mudanças de contrato. |
| **Customer/Supplier** | Relação onde o downstream tem poder de influenciar o contrato do upstream (ao contrário do Conformista). |
| **Shared Kernel** | Pequeno conjunto de modelos compartilhados entre contextos (ex: `CustomerId`, `Money` como Value Objects reaproveitados) — usado com extrema parcimônia para não recriar acoplamento. |

### 4.1 Regras de Nomenclatura (reafirmadas, agora no nível estratégico de eventos de integração)

| Categoria | Regra | Exemplo |
|---|---|---|
| **Domain Event** | Fato interno ao Bounded Context, passado, específico. | `OrderConfirmedEvent` |
| **Integration Event** | Versão "pública" do Domain Event, publicada no barramento (SNS/SQS) para outros contextos — nome idêntico ao Domain Event, mas com contrato versionado e estável (Published Language). | `OrderConfirmedEvent` (v1) publicado em `nexuscommerce.sales.order-confirmed` |
| **Command** | Verbo imperativo + substantivo + `Command`, sempre dentro de um único Bounded Context/Aggregate. | `ConfirmOrderCommand` |
| **Query** | Substantivo/pergunta + `Query`, nunca atravessa contexto sem Read Model dedicado. | `GetOrderByIdQuery` |

---

## 5. Regras de Ouro e Invariantes

1. **Referência entre Aggregates apenas por ID.** `Order` nunca guarda `Product` — apenas `ProductId` + snapshot (`ProductName`, `UnitPrice`) capturado no momento da compra. Isso vale entre **qualquer** par de Bounded Contexts do mapa acima.
2. **Uma transação = um Aggregate Root.** Nenhum Command Handler pode persistir dois Aggregate Roots na mesma unidade de trabalho. Sincronização entre eles é sempre via Domain Event → consistência eventual.
3. **Value Objects são imutáveis e validados na criação.** `Money`, `Address`, `Quantity`, `Email`, `Percentage` são `sealed record`, construídos via Factory Method que retorna `Result<T>` — nunca `new VO(...)` direto fora da fábrica.
4. **Domínio rico, sem setters públicos.** Toda mudança de estado passa por método de negócio que expressa intenção (`Confirm()`, `Cancel(reason)`, `AddItem(...)`) e retorna `Result`/`Result<T>`.
5. **Exceptions não controlam fluxo de negócio.** Regra violada = `Result.Failure(...)`. Exception é reservada para erro técnico/infraestrutura (ex: falha de conexão).
6. **Eventos são publicados após a persistência, nunca antes.** Ordem obrigatória: `Commit()` → depois `PublishAsync(DomainEvents)`. Publicar antes do commit cria risco de evento "fantasma" referenciando estado não persistido.
7. **Query nunca modifica estado.** Handlers de Query são proibidos de chamar `SaveChanges`/`CommitAsync`.
8. **Contexto downstream nunca lê o banco de dados de outro contexto diretamente.** Toda leitura cross-context é via Query explícita (porta no Domain) ou via projeção alimentada por evento.
9. **Snapshot de preço no pedido é imutável após confirmação.** `OrderItem.UnitPrice` reflete o valor no momento da compra — mudanças futuras em `Product.Price` não retroagem sobre pedidos já criados.

### 5.1 Fluxo Completo do Pedido (Criação → Confirmação Pós-Pagamento)

```
1. Cliente monta Cart (ShoppingCart context)
      │
      ▼
2. Checkout dispara CreateOrderCommand (Sales context)
      │  - Valida existência do Customer (Query em Identity/CRM)
      │  - Valida estoque disponível por item (Query em Catalog/Inventory)
      │  - Solicita preço final por item (Query em Pricing)
      ▼
3. Order.Create(customerId, shippingAddress)
      │  → dispara OrderCreatedEvent (Domain Event, ainda em memória)
      ▼
4. order.AddItem(productId, productName, unitPrice, quantity) para cada item
      │  → dispara OrderItemAddedEvent por item novo
      │  → CalculateTotal() recalcula Money total
      ▼
5. Persistência via IOrderRepository + IUnitOfWork.CommitAsync()
      │
      ▼
6. Publicação dos Domain Events como Integration Events (SNS/SQS)
      │  - OrderCreatedEvent → Inventory reserva estoque (ProductStockReservedEvent)
      │                       → Search atualiza sinais de comportamento (Conformista)
      ▼
7. Iniciar pagamento: Sales solicita a Payment context (Customer/Supplier)
      │  → Payment.Initiate(orderId, amount) → PaymentInitiatedEvent
      │  → ACL traduz para chamada ao PSP externo
      ▼
8. PSP confirma (assíncrono) → Payment recebe callback/webhook
      │  → payment.Confirm(transactionId) → PaymentConfirmedEvent
      ▼
9. Sales assina PaymentConfirmedEvent (Conformista em relação a Payment)
      │  → order.Confirm() [regra: apenas se Status == Pending e há itens]
      │  → dispara OrderConfirmedEvent
      ▼
10. OrderConfirmedEvent aciona:
       - Shipping context inicia Shipment (Customer/Supplier)
       - Notifications envia confirmação ao cliente (Conformista)
       - Catalog/Inventory converte reserva em baixa definitiva de estoque
```

**Caminhos de falha (Result.Failure, sem exceptions):**
- Estoque insuficiente no passo 2 → aborta antes de criar o `Order`.
- Pagamento recusado (`PaymentFailedEvent`) → `Order` permanece `Pending` ou transiciona para `Cancelled` conforme política de retry definida na Application layer; estoque reservado é liberado via evento compensatório (`ProductStockReleasedEvent`).
- Cliente cancela pedido `Pending` ou `Confirmed` → `order.Cancel(reason)` dispara `OrderCancelledEvent`, que aciona liberação de estoque e, se aplicável, estorno via Payment context.

---

## 6. Débito Técnico e Pontos de Atenção Assumidos (KISS)

- **Search/Recommendation** não terá Aggregate Root tático nesta fase — tratado como read model alimentado por eventos. Se o roadmap evoluir para ranqueamento com regras de negócio complexas (ex: leilão de posição patrocinada), deve ser promovido a Bounded Context com Aggregate próprio.
- **Reputação/Reviews** foi classificado como Supporting assumindo modelo single-seller. Caso o NexusCommerce evolua para marketplace multi-vendedor, reclassificar como Core e revisar todo o Context Map (Reputação passaria a influenciar Pricing e ranking de Search).
- **Payment Aggregate** mantém apenas o necessário para orquestrar estado da transação; qualquer lógica de antifraude, split de pagamento ou parcelamento fica no Generic subdomain (gateway), não no domínio.

---

*Documento gerado como camada estratégica da fundação do NexusCommerce, complementar a `contexto.txt`, `linguagem-ubiqua.md` e `arquitetura-padroes.md`. Serve de base para o refinamento tático das próximas Tasks do checklist de domínio.*
