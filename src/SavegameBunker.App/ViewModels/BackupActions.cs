using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// Starts a backup as a queued operation. It writes no row and no status: the result goes to the queue
/// through <c>ReportGameCompleted</c>, and the bridge shows it (APP-01, APP-03).
/// </summary>
internal sealed class BackupActions
{
    private readonly IShellEngine _engine;
    private readonly StatusSweep _sweep;

    /// <summary>Creates the actions over <paramref name="engine"/>; <paramref name="sweep"/> makes the check each backup owes its game.</summary>
    public BackupActions(IShellEngine engine, StatusSweep sweep)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(sweep);
        _engine = engine;
        _sweep = sweep;
    }

    /// <summary>
    /// Starts a backup of <paramref name="game"/> as the Backup button does: reuse a matching archive and keep
    /// what could be read. A busy queue answers with a result that is not started and nothing changes.
    /// </summary>
    public StartResult Start(CatalogLoad catalog, GameId game)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(game);
        return _engine.Queue.TryStart(new OperationRequest(
            OperationKind.Backup,
            async (context, cancellationToken) =>
            {
                context.SetCurrentGame(game);
                EnsureBackupResult result = await _engine
                    .BackUpAsync(new EnsureBackupRequest(catalog, game, EnsureBackupOptions.ForBackupButton, context.Id), null, cancellationToken)
                    .ConfigureAwait(false);
                context.ReportGameCompleted(game, result);

                // The same operation reports the game's status as a second completion, so the row says "just now"
                // without a sweep. A cancelled operation stops here: the game keeps its state.
                cancellationToken.ThrowIfCancellationRequested();
                await _sweep.CheckAfterWorkAsync(context, catalog, game, cancellationToken).ConfigureAwait(false);
            }));
    }
}
