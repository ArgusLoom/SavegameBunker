namespace SavegameBunker.Core.Outcomes;

/// <summary>
/// The outcome of an operation that yields a value: either the value or an <see cref="OperationError"/>.
/// </summary>
/// <remarks>
/// Replaces the v1 <c>bool TryX(out value, out error)</c> shape, so no Core member has an
/// <c>out</c> parameter and a caller cannot read a value from a failed call. Create instances
/// through <see cref="Result.Ok{T}"/> and <see cref="Result.Fail{T}"/>.
/// </remarks>
/// <typeparam name="T">The value type of a successful result.</typeparam>
public sealed class Result<T>
{
    internal Result(T? value, OperationError? error)
    {
        Value = value;
        Error = error;
    }

    /// <summary>True when the operation succeeded and <see cref="Value"/> is set.</summary>
    public bool IsSuccess => Error is null;

    /// <summary>The value of a successful result; default for a failed one.</summary>
    public T? Value { get; }

    /// <summary>The failure of a failed result; null for a successful one.</summary>
    public OperationError? Error { get; }

    /// <summary>RED stub: no cancelled case yet.</summary>
    public bool IsCancelled => false;
}

/// <summary>
/// Factories for <see cref="Result{T}"/>. They live on this non-generic class because the
/// analyzer rule CA1000 forbids static members on generic types.
/// </summary>
public static class Result
{
    /// <summary>A successful result carrying <paramref name="value"/>.</summary>
    public static Result<T> Ok<T>(T value) => new(value, null);

    /// <summary>RED stub.</summary>
    public static Result<T> Cancelled<T>() => new(default, null);

    /// <summary>A failed result carrying <paramref name="error"/>.</summary>
    public static Result<T> Fail<T>(OperationError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(default, error);
    }
}
