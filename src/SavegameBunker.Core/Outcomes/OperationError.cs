namespace SavegameBunker.Core.Outcomes;

/// <summary>
/// Why an operation failed: a code, the values a message is formatted with, and optional
/// diagnostic detail. Services return it inside <see cref="Result{T}"/> instead of throwing across
/// their boundary.
/// </summary>
/// <remarks>
/// The constructor is private so every error is built through <see cref="Of"/>, which keeps the
/// argument list in the order the code documents. <see cref="Detail"/> carries exception text for
/// the log only; it is never the user-facing message, because exception wording differs between
/// operating systems and would make the same failure read differently on each.
/// </remarks>
public sealed record OperationError
{
    private OperationError(ErrorCode code, IReadOnlyList<string> arguments)
    {
        Code = code;
        Arguments = arguments;
    }

    /// <summary>What went wrong.</summary>
    public ErrorCode Code { get; }

    /// <summary>The parameters a message for <see cref="Code"/> is formatted with, in the order the code documents.</summary>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>Exception text for diagnostics only; never shown as the message.</summary>
    public string? Detail { get; private init; }

    /// <summary>
    /// The code of the failure underneath this one, when a step reports its own reason (a verification that failed
    /// because the archive was locked, corrupt or unreadable); null otherwise. Structured, so a view can word the
    /// two apart; it carries no text of its own and is never part of <see cref="Arguments"/>.
    /// </summary>
    public ErrorCode? Cause { get; private init; }

    /// <summary>Builds an error for <paramref name="code"/> with the arguments its message needs.</summary>
    public static OperationError Of(ErrorCode code, params string[] arguments) => new(code, arguments);

    /// <summary>Returns a copy that carries <paramref name="detail"/> for diagnostics.</summary>
    public OperationError WithDetail(string detail) => this with { Detail = detail };

    /// <summary>Returns a copy that records <paramref name="cause"/>, the code of the failure underneath.</summary>
    public OperationError WithCause(ErrorCode cause) => this with { Cause = cause };
}
