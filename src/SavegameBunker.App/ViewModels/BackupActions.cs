using System.Globalization;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.ViewModels;

/// <summary>What the window says about the end of a backup (UI-SPEC section 9): a snackbar, a dialog, or nothing.</summary>
internal abstract record BackupPresentation;

/// <summary>A snackbar with at most one follow-up.</summary>
/// <param name="Text">The message.</param>
/// <param name="ActionText">The label of the follow-up, or null.</param>
/// <param name="Action">What the follow-up does.</param>
internal sealed record SnackbarPresentation(string Text, string? ActionText = null, Action? Action = null) : BackupPresentation;

/// <summary>A dialog that names the cause and, where there is one, the fix.</summary>
/// <param name="Request">The dialog.</param>
internal sealed record DialogPresentation(DialogRequest Request) : BackupPresentation;

/// <summary>A cancel says nothing: the row keeps its state and no archive was written.</summary>
internal sealed record NoPresentation : BackupPresentation
{
    /// <summary>The one value.</summary>
    public static NoPresentation Instance { get; } = new();
}

/// <summary>What a result's follow-up buttons do; the shell supplies them.</summary>
/// <param name="ShowInFolder">Opens the folder of an archive, given the archive's path.</param>
/// <param name="BackUpAnyway">Writes a new archive of a game although nothing changed.</param>
/// <param name="ChooseBackupFolder">Asks for another backup folder.</param>
/// <param name="CheckAgain">Reads the games list and checks every game again.</param>
internal sealed record BackupFollowUps(Action<string> ShowInFolder, Action<GameId> BackUpAnyway, Action ChooseBackupFolder, Action CheckAgain);

/// <summary>
/// Starts a backup as a queued operation. It writes no row and no status: the result goes to the queue
/// through <c>ReportGameCompleted</c>, and the bridge shows it (APP-01, APP-03).
/// </summary>
internal sealed class BackupActions
{
    private readonly IShellEngine _engine;
    private readonly StatusSweep _sweep;
    private readonly IProgress<OperationProgress>? _progress;

    /// <summary>
    /// Creates the actions over <paramref name="engine"/>; <paramref name="sweep"/> makes the check each backup owes its game
    /// and <paramref name="progress"/> receives the engine's progress reports.
    /// </summary>
    public BackupActions(IShellEngine engine, StatusSweep sweep, IProgress<OperationProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(sweep);
        _engine = engine;
        _sweep = sweep;
        _progress = progress;
    }

    /// <summary>Chooses what the window says about <paramref name="result"/> of the game <paramref name="name"/>.</summary>
    public static BackupPresentation Present(
        GameId game,
        string name,
        long? saveBytes,
        EnsureBackupResult result,
        DateTime nowLocal,
        CultureInfo culture,
        BackupFollowUps followUps) => NoPresentation.Instance;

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
                    .BackUpAsync(new EnsureBackupRequest(catalog, game, EnsureBackupOptions.ForBackupButton, context.Id), _progress, cancellationToken)
                    .ConfigureAwait(false);
                context.ReportGameCompleted(game, result);

                // The same operation reports the game's status as a second completion, so the row says "just now"
                // without a sweep. A cancelled operation stops here: the game keeps its state.
                cancellationToken.ThrowIfCancellationRequested();
                await _sweep.CheckAfterWorkAsync(context, catalog, game, cancellationToken).ConfigureAwait(false);
            }));
    }
}
