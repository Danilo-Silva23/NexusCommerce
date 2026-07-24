namespace NexusCommerce.Application.Common;

/// <summary>
/// Abstrai a transação da Unit of Work do EF Core. Cada Command Handler persiste
/// exatamente um Aggregate Root por chamada de CommitAsync (Regra de Ouro #2 do
/// design estratégico: "Uma transação = um Aggregate Root").
/// </summary>
public interface IUnitOfWork
{
    Task<bool> CommitAsync(CancellationToken cancellationToken = default);
}
