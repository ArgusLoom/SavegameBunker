namespace SavegameBunker.Core.Outcomes;

/// <summary>
/// The outcome of an operation that yields a value: the value, an <see cref="OperationError"/>, or
/// Cancelled.
/// </summary>
/// <remarks>
/// Replaces the v1 <c>bool TryX(out value, out error)</c> shape, so no Core member has an
/// <c>out</c> parameter and a caller cannot read a value from a failed call. Create instances
/// through <see cref="Result.Ok{T}"/>, <see cref="Result.Fail{T}"/> and <see cref="Result.Cancelled{T}"/>.
/// Cancelled is an outcome, not an error, so it has no <see cref="ErrorCode"/> (CONT-06).
/// </remarks>
/// <typeparam name="T">The value type of a successful result.</typeparam>
public sealed class Result<T>
{
    internal Result(T? value, OperationError? error, bool isCancelled = false)
    {
        Value = value;
        Error = error;
        IsCancelled = isCancelled;
    }

    /// <summary>True when the operation succeeded and <see cref="Value"/> is set.</summary>
    public bool IsSuccess => Error is null && !IsCancelled;

    /// <summary>True when the caller cancelled the operation; there is then neither a value nor an error.</summary>
    public bool IsCancelled { get; }

    /// <summary>The value of a successful result; default for any other.</summary>
    public T? Value { get; }

    /// <summary>The failure of a failed result; null for a successful or cancelled one.</summary>
    public OperationError? Error { get; }
}

/// <summary>
/// Factories for <see cref="Result{T}"/>. They live on this non-generic class because the
/// analyzer rule CA1000 forbids static members on generic types.
/// </summary>
public static class Result
{
    /// <summary>A successful result carrying <paramref name="value"/>.</summary>
    public static Result<T> Ok<T>(T value) => new(value, null);

    /// <summary>A failed result carrying <paramref name="error"/>.</summary>
    public static Result<T> Fail<T>(OperationError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(default, error);
    }

    /// <summary>
    /// A result for an operation the caller cancelled. Operation-specific unions (such as the
    /// backup facade's) carry their own Cancelled case and never mix with this one.
    /// </summary>
    public static Result<T> Cancelled<T>() => new(default, null, isCancelled: true);
}
