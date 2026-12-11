namespace SavegameBunker.Core.Backup;

/// <summary>One game's row as a bulk run sees it.</summary>
/// <param name="Name">The game's display name.</param>
/// <param name="Verdict">The row's status verdict.</param>
/// <param name="IsBusy">True while the row is already on its own backup or restore.</param>
/// <param name="IsSelected">True when the user ticked the row.</param>
public sealed record BulkCandidate(string Name, StatusVerdictKind Verdict, bool IsBusy, bool IsSelected);

/// <summary>The shape of the sentence that closes a bulk run; Phase 7 turns it into text.</summary>
public enum BulkRunOutcomeKind
{
    /// <summary>One game was handled and it worked.</summary>
    SingleSucceeded,

    /// <summary>Several games were handled and all worked.</summary>
    AllSucceeded,

    /// <summary>At least one game failed.</summary>
    PartialFailure,

    /// <summary>Nothing failed but some games were declined or never reached, so the run never claims "all".</summary>
    PartialSkipped,

    /// <summary>Nothing was covered and nothing failed: no game was restored (or backed up), or the run had no target.</summary>
    Cancelled,
}

/// <summary>How a bulk run closed: a kind, two counts and the names the sentence reports.</summary>
/// <param name="Kind">The shape of the closing sentence.</param>
/// <param name="Succeeded">How many games worked.</param>
/// <param name="Attempted">How many games the run covered.</param>
/// <param name="Names">The game named by a single success, the failed games, or the declined games; empty otherwise.</param>
public sealed record BulkRunOutcome(BulkRunOutcomeKind Kind, int Succeeded, int Attempted, IReadOnlyList<string> Names);

/// <summary>
/// The pure rules every bulk path shares (BAK-14): which rows a bulk run covers and how it closes. They
/// return kinds, counts and names, never sentences; the text belongs to the App's resources in Phase 7.
/// </summary>
public static class BulkRunRules
{
    /// <summary>
    /// The rows a "back up what changed" run covers: every row whose verdict <see cref="BackupNeed.Of"/>
    /// accepts and that is not busy, in input order.
    /// </summary>
    /// <param name="rows">The rows, in the order they are shown.</param>
    public static IReadOnlyList<BulkCandidate> ChangedTargets(IReadOnlyList<BulkCandidate> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return [.. rows.Where(row => BackupNeed.Of(row.Verdict) && !row.IsBusy)];
    }

    /// <summary>The ticked rows that are not busy, in input order, whatever their verdict.</summary>
    /// <param name="rows">The rows, in the order they are shown.</param>
    public static IReadOnlyList<BulkCandidate> SelectedTargets(IReadOnlyList<BulkCandidate> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return [.. rows.Where(row => row.IsSelected && !row.IsBusy)];
    }

    /// <summary>
    /// How a bulk backup of <paramref name="targets"/> closes, given the games that failed. A run with no target
    /// covered nothing, so it is <see cref="BulkRunOutcomeKind.Cancelled"/> and never "all succeeded".
    /// </summary>
    /// <param name="targets">The games the run covered.</param>
    /// <param name="failed">The games that failed.</param>
    public static BulkRunOutcome BackupOutcome(IReadOnlyList<string> targets, IReadOnlyList<string> failed)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(failed);
        if (failed.Count > 0)
        {
            return new BulkRunOutcome(BulkRunOutcomeKind.PartialFailure, targets.Count - failed.Count, targets.Count, failed);
        }

        return targets.Count == 0
            ? new BulkRunOutcome(BulkRunOutcomeKind.Cancelled, 0, 0, [])
            : Succeeded(targets);
    }

    /// <summary>
    /// How a bulk restore of <paramref name="targets"/> closes. Cancelled when nothing was restored and
    /// nothing failed; a failure wins over a decline. Success is claimed only when every target was restored:
    /// fewer than <c>targets</c> with no failure (a decline, or a cancel before the last game) is
    /// <see cref="BulkRunOutcomeKind.PartialSkipped"/>, which names the declined games and none when the rest
    /// were simply never reached.
    /// </summary>
    /// <param name="targets">The games the run covered.</param>
    /// <param name="restored">How many games were restored.</param>
    /// <param name="failed">The games that failed.</param>
    /// <param name="declined">The games the user declined.</param>
    public static BulkRunOutcome RestoreOutcome(
        IReadOnlyList<string> targets, int restored, IReadOnlyList<string> failed, IReadOnlyList<string> declined)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(failed);
        ArgumentNullException.ThrowIfNull(declined);

        if (failed.Count == 0 && (restored == 0 || targets.Count == 0))
        {
            return new BulkRunOutcome(BulkRunOutcomeKind.Cancelled, 0, targets.Count, []);
        }

        if (failed.Count > 0)
        {
            return new BulkRunOutcome(BulkRunOutcomeKind.PartialFailure, restored, targets.Count, failed);
        }

        return declined.Count > 0 || restored < targets.Count
            ? new BulkRunOutcome(BulkRunOutcomeKind.PartialSkipped, restored, targets.Count, declined)
            : Succeeded(targets);
    }

    private static BulkRunOutcome Succeeded(IReadOnlyList<string> targets) =>
        targets.Count == 1
            ? new BulkRunOutcome(BulkRunOutcomeKind.SingleSucceeded, 1, 1, [targets[0]])
            : new BulkRunOutcome(BulkRunOutcomeKind.AllSucceeded, targets.Count, targets.Count, []);
}
