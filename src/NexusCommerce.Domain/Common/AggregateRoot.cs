namespace NexusCommerce.Domain.Common;

public abstract class AggregateRoot<TId> : Entity<TId> where TId : notnull
{
    private readonly List<IDomainEvent> _domainEvents = new();

    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents.AsReadOnly();

    /// <summary>
    /// Contador de versão para controle de concorrência otimista (preparação
    /// para o Débito #3). Incrementa a cada AddDomainEvent — hook natural,
    /// já que toda mutação de estado relevante neste projeto dispara um evento.
    ///
    /// Quando a Infrastructure existir, mapear como concurrency token do EF
    /// Core (ex: `.IsConcurrencyToken()` no Fluent API, já que Postgres não
    /// tem um tipo `rowversion` nativo como SQL Server). Isso faz um UPDATE
    /// concorrente sobre a MESMA versão falhar com DbUpdateConcurrencyException
    /// em vez de sobrescrever silenciosamente (lost update) — o núcleo técnico
    /// do Débito #3. Sozinho, este campo não fecha o débito: ele só detecta o
    /// conflito; quem decide o que fazer com o conflito (retry, compensação)
    /// continua sendo responsabilidade do caller.
    /// </summary>
    public int Version { get; private set; }

    protected AggregateRoot() { }

    protected AggregateRoot(TId id) : base(id) { }

    protected void AddDomainEvent(IDomainEvent domainEvent)
    {
        _domainEvents.Add(domainEvent);
        Version++;
    }

    public void ClearDomainEvents() => _domainEvents.Clear();
}
