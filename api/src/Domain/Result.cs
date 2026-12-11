namespace LifeOS.Identity.Domain;

/// <summary>
/// Represents a domain or validation error with a stable machine-readable code.
/// </summary>
public sealed record DomainError(string Code, string Message);

/// <summary>
/// Represents the outcome of an operation that can succeed or fail with a <see cref="DomainError"/>.
/// </summary>
public readonly record struct Result
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public DomainError? Error { get; }

    private Result(bool isSuccess, DomainError? error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    public static Result Success() => new(true, null);
    public static Result Failure(string code, string message) => new(false, new DomainError(code, message));
    public static Result Failure(DomainError error) => new(false, error);
}

/// <summary>
/// Represents the outcome of an operation returning <typeparamref name="T"/>.
/// </summary>
public readonly record struct Result<T>
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public T? Value { get; }
    public DomainError? Error { get; }

    private Result(bool isSuccess, T? value, DomainError? error)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
    }

    public static Result<T> Success(T value) => new(true, value, null);
    public static Result<T> Failure(string code, string message) => new(false, default, new DomainError(code, message));
    public static Result<T> Failure(DomainError error) => new(false, default, error);
}
