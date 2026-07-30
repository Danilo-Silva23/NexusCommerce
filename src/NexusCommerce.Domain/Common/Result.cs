namespace NexusCommerce.Domain.Common;

/// <summary>
/// Categoria do erro — existe só pra permitir que a API mapeie Result.Failure
/// pro código HTTP certo (404/409/400) sem recorrer a parsing de string.
/// Default é Validation em toda a API pública, então nenhum Result.Failure(...)
/// já escrito no projeto precisa mudar — só os que representam "não encontrado"
/// ou "conflito" passam a informar isso explicitamente.
/// </summary>
public enum ErrorType
{
    /// <summary>Regra de negócio violada ou input inválido. Mapeia para 400.</summary>
    Validation = 0,

    /// <summary>Recurso referenciado não existe. Mapeia para 404.</summary>
    NotFound = 1,

    /// <summary>Estado atual conflita com a operação (duplicado, corrida de concorrência). Mapeia para 409.</summary>
    Conflict = 2
}

public class Result
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public string Error { get; }
    public ErrorType ErrorType { get; }

    protected internal Result(bool isSuccess, string error, ErrorType errorType = ErrorType.Validation)
    {
        if (isSuccess && !string.IsNullOrEmpty(error))
            throw new InvalidOperationException("A successful result cannot have an error message.");

        if (!isSuccess && string.IsNullOrEmpty(error))
            throw new InvalidOperationException("A failed result must have an error message.");

        IsSuccess = isSuccess;
        Error = error;
        ErrorType = errorType;
    }

    public static Result Success() => new(true, string.Empty);

    public static Result Failure(string error, ErrorType errorType = ErrorType.Validation) => new(false, error, errorType);

    public static Result<T> Success<T>(T value) => new(value, true, string.Empty);

    public static Result<T> Failure<T>(string error, ErrorType errorType = ErrorType.Validation) => new(default!, false, error, errorType);
}

public sealed class Result<T> : Result
{
    private readonly T _value;

    public T Value => IsSuccess
        ? _value
        : throw new InvalidOperationException("Cannot access the value of a failed result.");

    internal Result(T value, bool isSuccess, string error, ErrorType errorType = ErrorType.Validation)
        : base(isSuccess, error, errorType)
    {
        _value = value;
    }
}
