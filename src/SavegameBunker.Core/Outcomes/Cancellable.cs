namespace SavegameBunker.Core.Outcomes;

/// <summary>
/// The one helper that turns the caller's cancellation into the caller's own Cancelled outcome and
/// runs cleanup under <see cref="CancellationToken.None"/> (CONT-06), so no service writes its own
/// cancellation plumbing.
/// </summary>
/// <remarks>
/// Services never throw across their boundary, so each service maps the other exceptions to its own
/// failure case around this helper; here they only propagate after the cleanup ran. Restore checks the
/// token only at stage boundaries (D4), so a body decides where cancellation can take effect and this
/// helper only recognises the result.
/// </remarks>
public static class Cancellable
{
    /// <summary>
    /// Runs <paramref name="body"/> under <paramref name="cancellationToken"/> and returns its value,
    /// or <paramref name="onCancelled"/>'s when the caller cancelled.
    /// </summary>
    /// <typeparam name="T">The service's own outcome type; it carries its own Cancelled case.</typeparam>
    /// <param name="body">The work; it receives the caller's token and observes it at its own boundaries.</param>
    /// <param name="onCancelled">Builds the Cancelled outcome of the caller's outcome type.</param>
    /// <param name="cleanup">
    /// Optional cleanup, run exactly once after the body in every case, including when the token was
    /// already cancelled and the body was skipped. It receives <see cref="CancellationToken.None"/>
    /// because cleanup after a cancellation must still complete.
    /// </param>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <returns>
    /// The body's value; <paramref name="onCancelled"/>'s value when the token was cancelled before the
    /// start or the body was cancelled through it. Cancellation requested after the body returned
    /// does not change the body's outcome.
    /// </returns>
    /// <remarks>
    /// A cleanup exception never replaces the body's exception or a Cancelled outcome: it is dropped
    /// in those two cases, because the body's result is the information the caller needs. It
    /// propagates only when the body returned normally.
    /// </remarks>
    public static async Task<T> RunAsync<T>(
        Func<CancellationToken, Task<T>> body,
        Func<T> onCancelled,
        Func<CancellationToken, Task>? cleanup,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(onCancelled);

        if (cancellationToken.IsCancellationRequested)
        {
            await RunCleanupQuietlyAsync(cleanup).ConfigureAwait(false);
            return onCancelled();
        }

        T result;
        try
        {
            result = await body(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await RunCleanupQuietlyAsync(cleanup).ConfigureAwait(false);
            return onCancelled();
        }
        catch
        {
            await RunCleanupQuietlyAsync(cleanup).ConfigureAwait(false);
            throw;
        }

        if (cleanup is not null)
            await cleanup(CancellationToken.None).ConfigureAwait(false);

        return result;
    }

    private static async Task RunCleanupQuietlyAsync(Func<CancellationToken, Task>? cleanup)
    {
        if (cleanup is null)
            return;

        try
        {
            await cleanup(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Dropped on purpose: the body's exception or the Cancelled outcome is what the caller needs.
        }
    }
}
