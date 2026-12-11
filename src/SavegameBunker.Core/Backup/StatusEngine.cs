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
/// is configured sanely. Reading archives is limited to their manifests, which are small.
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
            return new StatusReport(save, legacy, newest);
        }

        return new StatusReport(save, CompareWithBaseline(game, baseline.Archive, baseline.Manifest, newest, live), newest);
    }

    private StatusVerdict CompareWithBaseline(GameId game, StoredArchive baseline, Manifest manifest, StoredArchive newest, Snapshot live)
    {
        // Exact times (A1): a tolerance could call a same-length edit up to date; an exact comparison can only
        // raise a false alarm, which one Backup press settles.
        bool equal = Diff.Compare(manifest.ToSnapshot(live.Root), live, DiffOptions.ManifestMetadata).IsEqual;
        if (equal || _provenEqual.IsProvenEqual(game, baseline, live))
        {
            return new StatusVerdict(StatusVerdictKind.UpToDate, newest.TakenAt, null);
        }

        if (newest.Kind == ArchiveKind.Partial)
        {
            return new StatusVerdict(StatusVerdictKind.LastBackupPartial, newest.TakenAt, null);
        }

        // On the absolute time line, so a clock change between the backup and the save cannot misjudge the span.
        DateTimeOffset newestWrite = new(live.Files.Max(file => file.LastWriteUtc), TimeSpan.Zero);
        TimeSpan elapsed = newestWrite - baseline.Instant;
        return new StatusVerdict(StatusVerdictKind.Changed, newest.TakenAt, elapsed > TimeSpan.Zero ? elapsed : null);
    }

    private readonly record struct BaselineSearch((StoredArchive Archive, Manifest Manifest)? Baseline, bool V2WithoutBaseline);

    // The first archive in listing order that is not partial-named and whose manifest is complete. A legacy
    // archive (no manifest), a broken or locked one and a manifest that lists skipped paths are passed over, so one
    // bad archive never fails the check and any complete v2 archive beats a newer legacy one. Without a baseline,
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

            Result<Manifest?> read = await _store.ReadManifestAsync(archive, ct).ConfigureAwait(false);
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
