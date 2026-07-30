using NexusCommerce.Domain.Common;

namespace NexusCommerce.Application.Common;

public static class UnitOfWorkExtensions
{
    private const string ConcurrencyConflictMessage =
        "The record was modified by another operation before this change could be saved. Please retry the request.";

    public static async Task<Result> CommitOrConflictAsync(this IUnitOfWork unitOfWork, CancellationToken cancellationToken = default)
    {
        var committed = await unitOfWork.CommitAsync(cancellationToken);
        return committed ? Result.Success() : Result.Failure(ConcurrencyConflictMessage, ErrorType.Conflict);
    }
}
