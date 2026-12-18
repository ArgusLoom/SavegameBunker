using SavegameBunker.Core.Catalog;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The steps of the start, each a call into the shell. Each one runs after the one before it has ended, so a step that waits for the
/// player (a question, a report) holds every later step and nothing runs behind it (UI-SPEC section 12.5).
/// </summary>
/// <param name="Load">Reads the games list and puts its games in the window as Checking; returns what the load produced.</param>
/// <param name="Recover">Finishes, rolls back or asks about every interrupted restore; true when a dialog was shown.</param>
/// <param name="Leftovers">Puts the folders a restore left behind into the detail pane of their game; it runs beside the check of the games.</param>
/// <param name="Report">Reports damaged entries of the games list, or a list that could not be loaded; true when a dialog was shown.</param>
/// <param name="Sweep">Starts the check of every game.</param>
/// <param name="Remind">Asks once about games with play that is not backed up, unless a dialog was shown already (G1).</param>
internal sealed record StartupSteps(
    Func<CancellationToken, Task<CatalogLoad>> Load,
    Func<CancellationToken, Task<bool>> Recover,
    Func<CatalogLoad, CancellationToken, Task> Leftovers,
    Func<CatalogLoad, CancellationToken, Task<bool>> Report,
    Func<CatalogLoad, CancellationToken, Task> Sweep,
    Func<CatalogLoad, bool, CancellationToken, Task> Remind);

/// <summary>
/// The start of the app as a plain sequence of awaited steps (APP-11, UI-SPEC section 12.5): the games list is read and its games shown,
/// recovery looks after an interrupted restore, the damaged-list report is shown, the check of the games starts, and last the reminder
/// asks. The scan for left-behind folders starts with the check and runs beside it. It begins after the window is shown, so the window is
/// never held back.
/// </summary>
/// <remarks>
/// The scan for left-behind folders resolves each save folder, and a save folder that does not answer costs one path time limit. A scan
/// that ran before the check would hold the first result back by that much for every such folder, so it runs beside the check instead,
/// and only the reminder, which comes last, waits for it (07-13). Neither shows a dialog, so the order of the dialogs is still recovery,
/// report, reminder.
/// <para>
/// A step that throws is reported through <c>fault</c> and the later steps still run, so one broken step never leaves the window without
/// its check (T-07-37). Recovery needs no games list; every step after it that does is skipped when the load itself failed.
/// </para>
/// </remarks>
internal sealed class StartupFlow
{
    private readonly StartupSteps _steps;
    private readonly Action<Exception> _fault;

    /// <summary>Creates the flow over <paramref name="steps"/>; <paramref name="fault"/> hears every step that threw.</summary>
    public StartupFlow(StartupSteps steps, Action<Exception> fault)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(fault);
        _steps = steps;
        _fault = fault;
    }

    /// <summary>Runs every step in order and returns when the last one has ended. Cancelling <paramref name="cancellationToken"/> ends it with an <see cref="OperationCanceledException"/>.</summary>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        CatalogLoad? load = await GuardAsync(_steps.Load, cancellationToken).ConfigureAwait(false);
        bool shown = await GuardAsync(_steps.Recover, cancellationToken).ConfigureAwait(false);
        if (load is null)
        {
            return;
        }

        shown |= await GuardAsync(token => _steps.Report(load, token), cancellationToken).ConfigureAwait(false);
        await GuardStepAsync(token => _steps.Sweep(load, token), cancellationToken).ConfigureAwait(false);

        // The sweep step only starts the check, so the scan begins while the check runs.
        await GuardStepAsync(token => _steps.Leftovers(load, token), cancellationToken).ConfigureAwait(false);
        await GuardStepAsync(token => _steps.Remind(load, shown, token), cancellationToken).ConfigureAwait(false);
    }

    private Task<bool> GuardStepAsync(Func<CancellationToken, Task> step, CancellationToken cancellationToken) =>
        GuardAsync(async token =>
        {
            await step(token).ConfigureAwait(false);
            return true;
        }, cancellationToken);

#pragma warning disable CA1031 // Whatever one step throws must be reported and must not stop the steps after it.
    private async Task<T?> GuardAsync<T>(Func<CancellationToken, Task<T>> step, CancellationToken cancellationToken)
    {
        try
        {
            return await step(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            _fault(exception);
            return default;
        }
    }
#pragma warning restore CA1031
}
