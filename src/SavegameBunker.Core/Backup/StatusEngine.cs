using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// The status check (BAK-09, BAK-10, BAK-14): one metadata-only walk of the save folder, the right baseline
/// archive, one comparison and one verdict. The row status, the bulk "back up all changed" button and the
/// startup reminder all read this one result. Built once inside <see cref="EngineServices.Create"/>.
/// </summary>
/// <remarks>
/// Status is a hint and gates nothing: a restore always takes a safety copy first (OD13) and "Back up" decides
/// by content (OD18), so a wrong verdict here costs one extra backup and never lost data. It still must never
/// say "up to date" for data it did not fully read, which is why every doubt ends in
/// <see cref="StatusVerdictKind.Changed"/> or <see cref="StatusVerdictKind.NotFullyChecked"/>.
/// <para>
/// It walks without opening a save file, so an online-only OneDrive file is never downloaded by a sweep
/// (BAK-09), writes nothing and creates no folder. It runs no layout check for the same reason: the check
/// belongs to the actions that mutate (CAT-03), and a status row must not depend on whether the backup folder
/// is configured sanely. Reading archives is limited to their manifests, which are small, and their central directories:
/// a list of files that does not fit its own archive is read as a manifest that cannot be read (D-04).
/// </para>
/// <para>
/// Verdict precedence, first match wins: (1) a save folder template that does not expand is a path error with
/// no save data; (2) an unreachable backup folder; (3) a missing or provably empty save folder is "no save data",
/// while one that could not be listed is "no saves" but goes on; (4) no archive is "never backed up"; (5) any
/// unreadable live path is "not fully checked"; (6) the baseline is the first archive in listing order that is not
/// partial and whose manifest is complete; without one, v1's mtime rule runs over every listed archive until the
/// first v2 backup (<see cref="LegacyComparer"/>), but only when no listed archive is or may be a v2 archive, and
/// otherwise the verdict is "not fully checked" because the manifest could not be read; (7) against a baseline the live set is compared at
/// <see cref="DiffOptions.ManifestMetadata"/> level: equal is up to date, so is a set this session proved equal by
/// content (<see cref="ProvenEqualCache"/>), otherwise a newest archive that is a <c>-partial</c> reads "last backup
/// partial" and anything else "changed". An archive whose manifest cannot be read is skipped as a baseline and never
/// fails the check.
/// </para>
/// </remarks>
public sealed class StatusEngine
{
    private readonly PathResolver _paths;
    private readonly CatalogService _catalogs;
    private readonly SaveFolders _saveFolders;
    private readonly ArchiveStore _store;
    private readonly ProvenEqualCache _provenEqual;
    private readonly TimeProvider _clock;

    internal StatusEngine(
        PathResolver paths,
        CatalogService catalogs,
        SaveFolders saveFolders,
        ArchiveStore store,
        ProvenEqualCache provenEqual,
        TimeProvider clock)
    {
        _paths = paths;
        _catalogs = catalogs;
        _saveFolders = saveFolders;
        _store = store;
        _provenEqual = provenEqual;
        _clock = clock;
    }

    /// <summary>
    /// Checks one game. Never throws for a file problem or an unknown game: an unreadable folder or archive is a
    /// verdict, not an exception, and a game that is not in the catalog reads as "no save data" with a path error. A cancel throws <see cref="OperationCanceledException"/>, as the walk beneath it does.
    /// </summary>
    /// <param name="catalog">The loaded catalog.</param>
    /// <param name="game">The game; one that is not in the catalog (a stale row) reads as "no save data" with a path error.</param>
    /// <param name="restoredArchiveTakenAt">
    /// Set right after a restore, naming the archive whose content is now on disk. Only the legacy rule reads it:
    /// once a v2 baseline exists the manifest comparison says the same thing exactly (C2).
    /// </param>
    /// <param name="ct">Cancels the walk and the manifest reads.</param>
    public async Task<StatusReport> CheckAsync(CatalogLoad catalog, GameId game, DateTime? restoredArchiveTakenAt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(game);

        Result<ResolvedGame> resolved = GameResolution.Resolve(catalog, game, _paths, _catalogs);
        if (!resolved.IsSuccess)
        {
            SaveSummary none = new(SaveFolderState.PathError, 0, 0, null, false, [], []);
            return new StatusReport(none, new StatusVerdict(StatusVerdictKind.NoSaveData, null, null), null);
        }

        ResolvedGame resolvedGame = resolved.Value!;
        WalkResult walk = await _saveFolders.WalkAsync(resolvedGame.SaveFolder, ct).ConfigureAwait(false);
        Snapshot live = walk.Snapshot;
        SaveSummary save = Summarize(walk);

        string? root = resolvedGame.BackupRoot;
        if (!_store.IsRootReachable(root))
        {
            return new StatusReport(save, new StatusVerdict(StatusVerdictKind.BackupFolderNotAvailable, null, null), null);
        }

        ArchiveListing listing = _store.List(root, game);
        StoredArchive? newest = listing.Archives.Count > 0 ? listing.Archives[0] : null;
        if (live.IsProvablyEmpty)
        {
            return new StatusReport(save, new StatusVerdict(StatusVerdictKind.NoSaveData, newest?.TakenAt, null), newest);
        }

        if (!listing.Readable)
        {
            // A folder nobody could look into is not "never backed up" (BHV-BACKUP-033): no comparison can be made.
            return new StatusReport(save, new StatusVerdict(StatusVerdictKind.BackupFolderNotAvailable, null, null), null);
        }

        if (newest is null)
        {
            return new StatusReport(save, new StatusVerdict(StatusVerdictKind.NeverBackedUp, null, null), null);
        }

        if (live.Unreadable.Count > 0)
        {
            return new StatusReport(save, new StatusVerdict(StatusVerdictKind.NotFullyChecked, newest.TakenAt, null), newest);
        }

        BaselineSearch search = await FindBaselineAsync(listing.Archives, ct).ConfigureAwait(false);
        if (search.Baseline is not { } baseline)
        {
            if (search.V2WithoutBaseline)
            {
                // A v2 archive exists but none of them could be read as a complete manifest: v1's mtime rule is
                // not allowed to answer for it, because after a restore it says "up to date" for content that differs.
                return new StatusReport(save, new StatusVerdict(StatusVerdictKind.NotFullyChecked, newest.TakenAt, null), newest);
            }

            StatusVerdict legacy = LegacyComparer.Compare(
                new LegacySave(true, save.LastModifiedLocal),
                backupRootReachable: true,
                [.. listing.Archives.Select(archive => new LegacyArchive(archive.TakenAt, archive.Kind == ArchiveKind.Partial))],
                restoredArchiveTakenAt);
            return new StatusReport(save, await WithSkippedCountAsync(legacy, newest, ct).ConfigureAwait(false), newest);
        }

        return new StatusReport(save, await CompareWithBaselineAsync(game, baseline.Archive, baseline.Manifest, listing.Archives, live, ct).ConfigureAwait(false), newest);
    }

    private async Task<StatusVerdict> CompareWithBaselineAsync(
        GameId game,
        StoredArchive baseline,
        Manifest manifest,
        IReadOnlyList<StoredArchive> archives,
        Snapshot live,
        CancellationToken ct)
    {
        StoredArchive newest = archives[0];

        // Exact times (A1): a tolerance could call a same-length edit up to date; an exact comparison can only
        // raise a false alarm, which one Backup press settles.
        bool equal = Diff.Compare(manifest.ToSnapshot(live.Root), live, DiffOptions.ManifestMetadata).IsEqual;
        if (equal || _provenEqual.IsProvenEqual(game, baseline, live))
        {
            return new StatusVerdict(StatusVerdictKind.UpToDate, newest.TakenAt, null);
        }

        // On the absolute time line, so a clock change between the backup and the save cannot misjudge the span.
        DateTimeOffset newestWrite = new(live.Files.Max(file => file.LastWriteUtc), TimeSpan.Zero);

        // A restore of an older archive leaves saves that equal that archive, not the baseline (D-04).
        StoredArchive? matched = await FindOlderMatchAsync(archives, baseline, live, newestWrite, ct).ConfigureAwait(false);
        if (matched is not null)
        {
            return new StatusVerdict(StatusVerdictKind.UpToDate, newest.TakenAt, null, matched);
        }

        if (newest.Kind == ArchiveKind.Partial)
        {
            return await WithSkippedCountAsync(new StatusVerdict(StatusVerdictKind.LastBackupPartial, newest.TakenAt, null), newest, ct).ConfigureAwait(false);
        }

        TimeSpan elapsed = newestWrite - baseline.Instant;
        return new StatusVerdict(StatusVerdictKind.Changed, newest.TakenAt, elapsed > TimeSpan.Zero ? elapsed : null);
    }

    // G16: a partial verdict says how many paths the newest archive missed. Only a partial verdict reads the manifest,
    // and the newest archive is never the baseline when it is partial, so the search has not read it. A legacy archive
    // has no manifest and a manifest that cannot be read is no reason to fail the check: both give no number. The count
    // is the length of the list the bounded manifest reader already validated (T-07-04).
    private async Task<StatusVerdict> WithSkippedCountAsync(StatusVerdict verdict, StoredArchive newest, CancellationToken ct)
    {
        if (verdict.Kind != StatusVerdictKind.LastBackupPartial)
        {
            return verdict;
        }

        Result<Manifest?> read = await _store.ReadManifestAsync(newest, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return read.Value is { IsComplete: false } manifest ? verdict with { SkippedCount = manifest.Skipped.Count } : verdict;
    }

    /// <summary>
    /// How far an archive's <see cref="StoredArchive.Instant"/> can lie before the moment the archive was really taken:
    /// the instant comes from the name stamp, which keeps whole seconds only (up to 1 s early), and an ambiguous hour at
    /// the end of daylight saving time resolves to the earlier of its two instants (up to 1 h early). The older-archive
    /// search skips an archive only when even this much slack leaves it earlier than the newest live write.
    /// </summary>
    private static readonly TimeSpan InstantSlack = TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1);

    /// <summary>
    /// The most manifests the older-archive search reads after a baseline mismatch (D-04). It bounds a folder holding
    /// many archives taken after a backdated save; reaching it costs one Backup press, because the row reads
    /// "changed" as it did before the search existed.
    /// </summary>
    private const int MaxOlderManifestReads = 20;

    // D-04: the restored files carry the manifest's last-write times, each written before that archive was taken, so
    // the newest live write is at or before the true time of the archive they came from. Complete archives are tried
    // newest first and an archive that cannot hold those times is skipped without a read, so play after the newest
    // backup (the ordinary "changed") reads nothing here. A legacy archive has no manifest and never matches.
    private async Task<StoredArchive?> FindOlderMatchAsync(
        IReadOnlyList<StoredArchive> archives,
        StoredArchive baseline,
        Snapshot live,
        DateTimeOffset newestWrite,
        CancellationToken ct)
    {
        int reads = 0;
        foreach (StoredArchive archive in archives)
        {
            if (archive.Kind == ArchiveKind.Partial
                || string.Equals(archive.FullPath, baseline.FullPath, StringComparison.Ordinal)
                || archive.Instant + InstantSlack < newestWrite)
            {
                continue;
            }

            if (reads == MaxOlderManifestReads)
            {
                return null;
            }

            reads++;
            Result<Manifest?> read = await _store.ReadFittingManifestAsync(archive, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (read.Value is { IsComplete: true } manifest
                && Diff.Compare(manifest.ToSnapshot(live.Root), live, DiffOptions.ManifestMetadata).IsEqual)
            {
                return archive;
            }
        }

        return null;
    }

    private readonly record struct BaselineSearch((StoredArchive Archive, Manifest Manifest)? Baseline, bool V2WithoutBaseline);

    // The first archive in listing order that is not partial-named and whose manifest is complete. A legacy
    // archive (no manifest), a broken or locked one and a manifest that lists skipped paths are passed over, so one
    // bad archive never fails the check and any complete v2 archive beats a newer legacy one. A list that does not fit
    // its archive (a v1 backup over restored saves, D-04) is one of those: saves equal to it may be in no archive.
    // Without a baseline,
    // V2WithoutBaseline says whether a passed-over archive is or may be a v2 archive: one whose manifest was read
    // but is not complete, or one that could not be read at all (locked, corrupt, offline), so nobody can say it
    // is a legacy archive.
    private async Task<BaselineSearch> FindBaselineAsync(IReadOnlyList<StoredArchive> archives, CancellationToken ct)
    {
        bool v2WithoutBaseline = false;
        foreach (StoredArchive archive in archives)
        {
            if (archive.Kind == ArchiveKind.Partial)
            {
                continue;
            }

            Result<Manifest?> read = await _store.ReadFittingManifestAsync(archive, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (read.Value is { IsComplete: true } manifest)
            {
                return new BaselineSearch((archive, manifest), false);
            }

            v2WithoutBaseline |= !read.IsSuccess || read.Value is not null;
        }

        return new BaselineSearch(null, v2WithoutBaseline);
    }

    private SaveSummary Summarize(WalkResult walk)
    {
        Snapshot live = walk.Snapshot;
        long files = live.Files.Count;
        long bytes = live.Files.Sum(file => file.Length);
        DateTime? lastModified = files == 0
            ? null
            : TimeZoneInfo.ConvertTimeFromUtc(live.Files.Max(file => file.LastWriteUtc), _clock.LocalTimeZone);
        return new SaveSummary(
            files == 0 ? SaveFolderState.NoSaves : SaveFolderState.Found,
            files,
            bytes,
            lastModified,
            SaveSetLimits.IsOversized(files, bytes),
            live.Unreadable,
            walk.Notes);
    }
}
