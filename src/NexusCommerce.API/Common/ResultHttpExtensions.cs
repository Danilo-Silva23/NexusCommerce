using NexusCommerce.Domain.Common;

namespace NexusCommerce.Api.Common;

public sealed record ErrorResponse(string Error);

public static class ResultHttpExtensions
{
    public static IResult ToHttpResult(this Result result)
    {
        if (result.IsSuccess)
            return Results.NoContent();

        return result.ErrorType switch
        {
            ErrorType.NotFound => Results.NotFound(new ErrorResponse(result.Error)),
            ErrorType.Conflict => Results.Conflict(new ErrorResponse(result.Error)),
            _ => Results.BadRequest(new ErrorResponse(result.Error))
        };
    }

    public static IResult ToHttpResult<T>(this Result<T> result)
    {
        if (result.IsSuccess)
            return Results.Ok(result.Value);

        return result.ErrorType switch
        {
            ErrorType.NotFound => Results.NotFound(new ErrorResponse(result.Error)),
            ErrorType.Conflict => Results.Conflict(new ErrorResponse(result.Error)),
            _ => Results.BadRequest(new ErrorResponse(result.Error))
        };
    }
}
