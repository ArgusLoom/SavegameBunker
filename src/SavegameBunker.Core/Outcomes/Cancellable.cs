namespace SavegameBunker.Core.Outcomes;

/// <summary>RED stub: runs the body and nothing else.</summary>
public static class Cancellable
{
    /// <summary>RED stub.</summary>
    public static async Task<T> RunAsync<T>(
        Func<CancellationToken, Task<T>> body,
        Func<T> onCancelled,
        Func<CancellationToken, Task>? cleanup,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        return await body(cancellationToken).ConfigureAwait(false);
    }
}
