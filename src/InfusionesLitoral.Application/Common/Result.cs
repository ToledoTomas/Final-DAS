namespace InfusionesLitoral.Application.Common;

/// <summary>
/// Representa el resultado controlado de una operación de aplicación sin valor de retorno.
/// </summary>
public class Result
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public string Error { get; }

    protected Result(bool isSuccess, string error)
    {
        IsSuccess = isSuccess;
        Error = error ?? string.Empty;
    }

    public static Result Success() => new(true, string.Empty);

    public static Result Failure(string error)
        => new(false, string.IsNullOrWhiteSpace(error) ? "Error desconocido." : error);

    public static Result<T> Success<T>(T value) => Result<T>.Success(value);

    public static Result<T> Failure<T>(string error) => Result<T>.Failure(error);
}

/// <summary>
/// Representa el resultado controlado de una operación de aplicación con un valor tipado.
/// </summary>
public sealed class Result<T> : Result
{
    public T? Value { get; }

    private Result(bool isSuccess, T? value, string error)
        : base(isSuccess, error)
    {
        Value = value;
    }

    public static Result<T> Success(T value) => new(true, value, string.Empty);

    public new static Result<T> Failure(string error)
        => new(false, default, string.IsNullOrWhiteSpace(error) ? "Error desconocido." : error);
}
