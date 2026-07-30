using Microsoft.EntityFrameworkCore;
using NexusCommerce.Application.Common;

namespace NexusCommerce.Infrastructure.Persistence;

/// <summary>
/// CommitAsync retorna false em conflito de concorrência otimista (Version
/// desatualizado — ver AggregateRoot.Version). ATENÇÃO: nenhum dos ~20
/// Command Handlers já escritos checa esse retorno hoje (todos fazem só
/// `await unitOfWork.CommitAsync(...)` e ignoram o bool). Essa é a peça que
/// falta pra fechar o Débito #3 de vez — não mexi nos handlers agora porque
/// isso toca TODOS eles de uma vez; fica como próximo passo explícito.
/// </summary>
public sealed class EfUnitOfWork(AppDbContext dbContext) : IUnitOfWork
{
    public async Task<bool> CommitAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
