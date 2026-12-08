namespace Talao.Core.Common;

public class Result
{
    protected Result(string? error) => Error = error;

    public string? Error { get; }
    public bool Succeeded => Error is null;

    public static Result Ok() => new(null);
    public static Result Fail(string error) => new(error);
    public static Result<T> Ok<T>(T value) => new(value, null);
}

public sealed class Result<T> : Result
{
    internal Result(T? value, string? error) : base(error) => Value = value;

    public T? Value { get; }

    public static new Result<T> Fail(string error) => new(default, error);

    public static implicit operator Result<T>(T value) => new(value, null);
}
