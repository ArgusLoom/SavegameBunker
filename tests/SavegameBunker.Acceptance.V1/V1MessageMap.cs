namespace SavegameBunker.Acceptance.V1;

/// <summary>One known v1 message and the code it maps to (RED stub).</summary>
public sealed record MessageRule<TCode>(TCode Code, string? Exact, string? Pattern, string Source);

/// <summary>Raised when a v1 message has no unique rule (RED stub).</summary>
public sealed class UnmappedV1MessageException : Exception
{
    public UnmappedV1MessageException(string? v1Message, int matchCount)
        : base("unmapped")
    {
        V1Message = v1Message;
        MatchCount = matchCount;
    }

    public string? V1Message { get; }

    public int MatchCount { get; }
}

/// <summary>Maps v1 message text to a code (RED stub).</summary>
public static class V1MessageMap
{
    public static TCode Map<TCode>(IReadOnlyList<MessageRule<TCode>> rules, string? message) =>
        throw new NotImplementedException();
}
