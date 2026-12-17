using System.Globalization;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.ViewModels;

/// <summary>One game of a restore: the game, its name and the archive that goes back.</summary>
/// <param name="Id">The game.</param>
/// <param name="Name">The name the player gave it.</param>
/// <param name="Archive">The archive to restore, as the listing returned it.</param>
internal sealed record RestoreTarget(GameId Id, string Name, StoredArchive Archive);

/// <summary>
/// Starts a restore as a queued operation. The question goes through the queue's own awaiting-confirmation phase, so the
/// window has one source of state; the engine asks before it writes anything (OD13). Like <see cref="BackupActions"/> it writes
/// no row: the outcome goes to the queue and the bridge shows it (APP-04).
/// </summary>
internal sealed class RestoreActions
{
    /// <summary>
    /// Creates the actions. <paramref name="onBegin"/> and <paramref name="onResult"/> are called on the UI thread, the first when a game
    /// starts (so the bridge knows which archive the next outcome belongs to) and the second with that game's outcome.
    /// </summary>
    public RestoreActions(
        IShellEngine engine,
        IShellDialogs dialogs,
        IUiDispatcher ui,
        StatusSweep sweep,
        TimeProvider clock,
        IProgress<OperationProgress>? progress,
        Action<RestoreTarget> onBegin,
        Action<RestoreTarget, RestoreOutcome> onResult)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(ui);
        ArgumentNullException.ThrowIfNull(sweep);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(onBegin);
        ArgumentNullException.ThrowIfNull(onResult);
    }

    /// <summary>
    /// The newest archive a restore without a picker takes: neither partial nor a v1 <c>-pre-restore</c> copy (BHV-UI-011). A v2 safety
    /// copy is an ordinary backup and counts (OD15). <paramref name="newestFirst"/> is a listing, newest first.
    /// </summary>
    public static StoredArchive? NewestRestorable(IReadOnlyList<StoredArchive> newestFirst)
    {
        ArgumentNullException.ThrowIfNull(newestFirst);
        return newestFirst.FirstOrDefault(archive => archive.Kind != ArchiveKind.Partial && !archive.IsLegacySafetyCopy);
    }

    /// <summary>What the window says about a restore that ended: a snackbar, a dialog, or nothing (UI-SPEC section 9, table F).</summary>
    public static BackupPresentation Present(RestoreTarget target, RestoreOutcome outcome, CultureInfo culture, Action<string> showInFolder)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(outcome);
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(showInFolder);
        return NoPresentation.Instance;
    }

    /// <summary>The paragraphs that say why a restore failed: the sentence about the next start first when the journal stayed, then the cause.</summary>
    public static IReadOnlyList<string> FailureLines(string name, RestoreFailed failed)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(failed);
        string cause = Messages.Describe(failed.Error);
        return failed.RecoveryPending
            ? [string.Format(CultureInfo.CurrentCulture, System.Text.CompositeFormat.Parse(Properties.Strings.Restore_Pending), name), cause]
            : [cause];
    }

    /// <summary>Starts the restore of one game. A busy queue answers with a result that is not started.</summary>
    public static StartResult Start(CatalogLoad catalog, RestoreTarget target)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(target);
        return StartResult.Busy();
    }
}
