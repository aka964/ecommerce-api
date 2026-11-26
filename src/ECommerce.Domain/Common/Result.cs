namespace ECommerce.Domain.Common;

/// <summary>Lets generic code (e.g. a validation pipeline) build a failed result of a given type.</summary>
public interface IFailureFactory<out TSelf>
{
    static abstract TSelf Failure(Error error);
}

/// <summary>Outcome of an operation that can fail for an expected, business reason.</summary>
public class Result : IFailureFactory<Result>
{
    private readonly Error? _error;

    protected Result(Error? error) => _error = error;

    public bool IsSuccess => _error is null;
    public bool IsFailure => !IsSuccess;

    /// <summary>The failure reason. Only valid when <see cref="IsFailure"/>.</summary>
    public Error Error => _error ?? throw new InvalidOperationException("A successful result has no error.");

    public static Result Success() => new(null);
    public static Result Failure(Error error) => new(error);

    public static implicit operator Result(Error error) => Failure(error);
}

public sealed class Result<T> : Result, IFailureFactory<Result<T>>
{
    private readonly T? _value;

    private Result(T value) : base(null) => _value = value;
    private Result(Error error) : base(error) { }

    /// <summary>The value. Only valid when <see cref="Result.IsSuccess"/>.</summary>
    public T Value => IsSuccess ? _value! : throw new InvalidOperationException("A failed result has no value.");

    public static Result<T> Success(T value) => new(value);
    public static new Result<T> Failure(Error error) => new(error);

    public static implicit operator Result<T>(T value) => Success(value);
    public static implicit operator Result<T>(Error error) => Failure(error);
}
