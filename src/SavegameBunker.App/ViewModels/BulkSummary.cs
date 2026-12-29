using System.Globalization;
using System.Text;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.ViewModels;

/// <summary>How a bulk backup ended, in the five counts of PA-05 and the one extra suffix.</summary>
/// <param name="BackedUp">Games whose backup wrote an archive, a partial one included.</param>
/// <param name="AlreadyUpToDate">Games whose archive was reused, or that had nothing to protect.</param>
/// <param name="Blocked">Games that cannot be backed up until the player changes something: a layout overlap, or a backup folder that is not there.</param>
/// <param name="Failed">Games whose backup failed for any other reason.</param>
/// <param name="Cancelled">Games that were cancelled or never reached.</param>
/// <param name="Incomplete">How many of the backed-up games ended with a partial archive; a suffix, not a sixth kind.</param>
internal sealed record BulkCounts(int BackedUp, int AlreadyUpToDate, int Blocked, int Failed, int Cancelled, int Incomplete)
{
    /// <summary>The games of the run: the five counts, which never overlap.</summary>
    public int Games => BackedUp + AlreadyUpToDate + Blocked + Failed + Cancelled;

    /// <summary>The counts of two groups of games together.</summary>
    public static BulkCounts operator +(BulkCounts left, BulkCounts right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new BulkCounts(
            left.BackedUp + right.BackedUp,
            left.AlreadyUpToDate + right.AlreadyUpToDate,
            left.Blocked + right.Blocked,
            left.Failed + right.Failed,
            left.Cancelled + right.Cancelled,
            left.Incomplete + right.Incomplete);
    }
}

/// <summary>One game of a bulk run.</summary>
/// <param name="Id">The game.</param>
/// <param name="Name">The name the player gave it.</param>
/// <param name="SaveBytes">The size of its save data from its last check, or null when no check read it.</param>
internal sealed record BulkTarget(GameId Id, string Name, long? SaveBytes);

/// <summary>What the verdict band keeps of a finished bulk run.</summary>
/// <param name="Counts">The counts of the run.</param>
/// <param name="FailedNames">The names of the games that failed, in run order.</param>
/// <param name="TooLargeNames">The names of the games whose backup the app cannot restore, in run order.</param>
/// <param name="Limits">The limits those backups are over, or null when there is none.</param>
internal sealed record BulkRunResult(BulkCounts Counts, IReadOnlyList<string> FailedNames, IReadOnlyList<string> TooLargeNames, RestoreLimits? Limits);

/// <summary>
/// The one pure function that turns the results of a bulk backup into counts (PA-05, T-07-25), and the words of the result line.
/// Every result lands in exactly one of the five counts, so a new kind of failure cannot go missing from the line.
/// </summary>
internal static class BulkSummary
{
    // A failure the player has to fix before the game can be backed up, as against one that may pass by itself (PA-05).
    private static readonly ErrorCode[] Blocking =
    [
        ErrorCode.LayoutSaveFolderContainsBackup,
        ErrorCode.LayoutSaveFolderInsideBackup,
        ErrorCode.LayoutUnknown,
        ErrorCode.BackupRootUnavailable,
    ];

    /// <summary>Counts <paramref name="outcomes"/>, one result per game of the run.</summary>
    public static BulkCounts Count(IEnumerable<EnsureBackupResult> outcomes)
    {
        ArgumentNullException.ThrowIfNull(outcomes);
        BulkCounts total = new(0, 0, 0, 0, 0, 0);
        foreach (EnsureBackupResult result in outcomes)
        {
            total += One(result);
        }

        return total;
    }

    /// <summary>Words the counts: "This run: 2 backed up · 1 already up to date · 0 blocked · 0 failed · 0 cancelled", plus "· 1 incomplete" when there is one.</summary>
    public static string Line(BulkCounts counts, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(counts);
        ArgumentNullException.ThrowIfNull(culture);
        string line = Format(
            Strings.Bulk_Summary,
            culture,
            counts.BackedUp.ToString("N0", culture),
            counts.AlreadyUpToDate.ToString("N0", culture),
            counts.Blocked.ToString("N0", culture),
            counts.Failed.ToString("N0", culture),
            counts.Cancelled.ToString("N0", culture));
        return counts.Incomplete > 0 ? line + Format(Strings.Bulk_Summary_Incomplete, culture, counts.Incomplete.ToString("N0", culture)) : line;
    }

    private static BulkCounts One(EnsureBackupResult result) => result.Match(
        created: _ => new BulkCounts(1, 0, 0, 0, 0, 0),
        reused: _ => new BulkCounts(0, 1, 0, 0, 0, 0),
        partialBackup: _ => new BulkCounts(1, 0, 0, 0, 0, 1),
        nothingToProtect: _ => new BulkCounts(0, 1, 0, 0, 0, 0),
        failed: failed => Blocking.Contains(failed.Error.Code) ? new BulkCounts(0, 0, 1, 0, 0, 0) : new BulkCounts(0, 0, 0, 1, 0, 0),
        cancelled: _ => new BulkCounts(0, 0, 0, 0, 1, 0));

    private static string Format(string template, CultureInfo culture, params object[] arguments) =>
        string.Format(culture, CompositeFormat.Parse(template), arguments);
}

/// <summary>
/// The games of one bulk backup and what the band needs to show the run: the place of the running game, the overall bytes and,
/// when it ends, the counts. Results reach it through the queue bridge, in the order the operation reported them.
/// </summary>
internal sealed class BulkRun
{
    private readonly Dictionary<GameId, long> _sizes = [];
    private readonly Dictionary<GameId, EnsureBackupResult> _results = [];

    /// <summary>Creates a run over <paramref name="targets"/>, in the order they are backed up.</summary>
    public BulkRun(IReadOnlyList<BulkTarget> targets)
    {
        ArgumentNullException.ThrowIfNull(targets);
        Targets = targets;
        foreach (BulkTarget target in targets)
        {
            if (target.SaveBytes is { } bytes)
            {
                _sizes[target.Id] = bytes;
            }
        }
    }

    /// <summary>The games, in the order of the run.</summary>
    public IReadOnlyList<BulkTarget> Targets { get; }

    /// <summary>The operation that runs it, or null before the queue reported the start.</summary>
    public OperationId? OperationId { get; private set; }

    /// <summary>The sum of the known save sizes; a game of unknown size is added when <see cref="Learn"/> is told its size.</summary>
    public long TotalBytes => _sizes.Values.Sum();

    /// <summary>The save sizes of the games that finished and were not cancelled.</summary>
    public long FinishedBytes => _results.Where(entry => BulkSummary.Count([entry.Value]).Cancelled == 0).Sum(entry => _sizes.GetValueOrDefault(entry.Key));

    /// <summary>Takes the operation that runs the games.</summary>
    public void Start(OperationId id) => OperationId = id;

    /// <summary>How many games have a result so far.</summary>
    public int FinishedCount => _results.Count;

    /// <summary>True when <paramref name="game"/> has a result.</summary>
    public bool HasResult(GameId game) => _results.ContainsKey(game);

    /// <summary>Takes the result of <paramref name="game"/>.</summary>
    public void Add(GameId game, EnsureBackupResult result)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(result);
        _results[game] = result;
    }

    /// <summary>Takes the size an engine report named for a game whose size no check had read; a size that is known stays.</summary>
    public void Learn(GameId game, long bytes)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (bytes > 0)
        {
            _sizes.TryAdd(game, bytes);
        }
    }

    /// <summary>The 1-based place of <paramref name="game"/> in the run, or 0 when it is not part of it.</summary>
    public int PlaceOf(GameId? game)
    {
        for (int index = 0; game is not null && index < Targets.Count; index++)
        {
            if (Targets[index].Id == game)
            {
                return index + 1;
            }
        }

        return 0;
    }

    /// <summary>The result of the run: every game without a result counts as cancelled, so the counts add up to the games of the run.</summary>
    public BulkRunResult Finish()
    {
        EnsureBackupResult[] outcomes = [.. Targets.Select(target => _results.GetValueOrDefault(target.Id) ?? EnsureBackupResult.Cancelled())];
        string[] failed = [.. Targets.Where(target => _results.TryGetValue(target.Id, out EnsureBackupResult? result) && BulkSummary.Count([result]).Failed == 1).Select(target => target.Name)];
        string[] tooLarge = [.. Targets.Where(target => _results.TryGetValue(target.Id, out EnsureBackupResult? result) && result.OverRestoreLimits is not null).Select(target => target.Name)];
        return new BulkRunResult(BulkSummary.Count(outcomes), failed, tooLarge, outcomes.Select(result => result.OverRestoreLimits).FirstOrDefault(limits => limits is not null));
    }
}
