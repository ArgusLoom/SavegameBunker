using System.Collections.Concurrent;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Scan;

/// <summary>One known game whose save folder holds data on this machine.</summary>
/// <param name="GameId">The table entry's stored id.</param>
/// <param name="DisplayName">The table entry's display name.</param>
/// <param name="ResolvedPath">The save folder the template resolved to.</param>
/// <param name="FileCount">The number of files the walk read in that folder.</param>
/// <param name="TotalBytes">The total length of those files.</param>
/// <param name="LastPlayedUtc">The newest last-write time of those files, taken as when the game was last played.</param>
public sealed record ScanHit(string GameId, string DisplayName, string ResolvedPath, int FileCount, long TotalBytes, DateTime? LastPlayedUtc = null);

/// <summary>How far a running scan is (BHV-SCAN-109).</summary>
/// <param name="Checked">How many folders have been walked to the end.</param>
/// <param name="Total">How many folders the scan walks; shared, unsafe, unresolved and already known entries are not among them.</param>
/// <param name="Found">How many of the walked folders are hits.</param>
/// <param name="Current">The display name of the game whose walk has just started or ended.</param>
public sealed record ScanProgress(int Checked, int Total, int Found, string? Current);

/// <summary>What a scan found and what it left out.</summary>
/// <param name="Hits">The hits, sorted by display name.</param>
/// <param name="SkippedSharedIds">The ids of entries left out because another entry uses the same template, sorted by display name.</param>
/// <param name="SkippedAlreadyKnown">How many entries the catalog already holds, by id or by resolved save folder.</param>
public sealed record ScanResult(IReadOnlyList<ScanHit> Hits, IReadOnlyList<string> SkippedSharedIds, int SkippedAlreadyKnown);

/// <summary>
/// Probes the bundled known-games table against this machine and reports which entries have save data
/// on disk (BAK-13). It is v1's scanner with the v2 walker as the folder reader.
/// </summary>
/// <remarks>
/// A hit is decided from a metadata-only walk (<see cref="SaveFolders.WalkAsync"/>): the scan opens no
/// save file, so it never touches a file a game holds and never downloads a cloud placeholder (T-04-31).
/// A folder is a hit when the walk read at least one file. A folder whose files are all unreadable, or
/// that holds only unreadable subfolders, is not offered (RESEARCH A7, an owner assumption to confirm):
/// the user can still add the game by hand, and its first backup then reports what it could not read.
/// A template that does not resolve, an id that is not a valid <see cref="GameId"/> and a missing folder
/// are no hit and no error, so one bad entry never aborts the scan.
/// </remarks>
public sealed class KnownGamesScanner
{
    /// <summary>The same bound the status sweep uses: a few folders on a sleeping network drive must not serialize the probe.</summary>
    private const int MaxDegreeOfParallelism = 4;

    private readonly PathResolver _paths;
    private readonly SaveFolders _saveFolders;

    internal KnownGamesScanner(PathResolver paths, SaveFolders saveFolders)
    {
        _paths = paths;
        _saveFolders = saveFolders;
    }

    /// <summary>
    /// Every <c>SaveDirTemplate</c> held by more than one entry of <paramref name="table"/>, compared on
    /// the template text without regard to case. Offering a shared folder once per entry would make
    /// catalog entries that back up the same folder into identical archives, and restoring one would
    /// overwrite the others' saves.
    /// </summary>
    /// <param name="table">The known-games table.</param>
    public static IReadOnlySet<string> SharedTemplates(IReadOnlyList<KnownGame> table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return table
            .GroupBy(entry => entry.SaveDirTemplate, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Scans <paramref name="table"/>. The order is the one v1 used: shared templates are named first, before
    /// any id or path check, so a shared entry is reported as shared whatever else is wrong with it; then ids
    /// that are not valid are dropped, templates are resolved, entries the catalog already holds are counted,
    /// and the remaining folders are walked.
    /// </summary>
    /// <param name="table">The known-games table, in any order.</param>
    /// <param name="catalog">The catalog's current games; an entry covered by id (any case) or by resolved path is skipped and counted.</param>
    /// <param name="ct">Cancels the walks.</param>
    public Task<ScanResult> ScanAsync(IReadOnlyList<KnownGame> table, IReadOnlyList<CatalogGame> catalog, CancellationToken ct) =>
        ScanAsync(table, catalog, null, ct);

    /// <summary>
    /// The same scan, saying how far it is: a report goes out when the walk of a folder starts and when it
    /// ends. Reports are made one at a time, so their figures never go down, and none is made once
    /// <paramref name="ct"/> is cancelled. With nothing to walk there is no report.
    /// </summary>
    /// <param name="table">The known-games table, in any order.</param>
    /// <param name="catalog">The catalog's current games.</param>
    /// <param name="progress">Receives the reports on the walking threads, or null. It runs inside the scan's lock, so it must return quickly.</param>
    /// <param name="ct">Cancels the walks.</param>
    public async Task<ScanResult> ScanAsync(
        IReadOnlyList<KnownGame> table, IReadOnlyList<CatalogGame> catalog, IProgress<ScanProgress>? progress, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(catalog);

        IReadOnlySet<string> shared = SharedTemplates(table);
        List<string> skippedShared =
        [
            .. table
                .Where(entry => shared.Contains(entry.SaveDirTemplate))
                .OrderBy(entry => entry.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(entry => entry.Id, StringComparer.Ordinal)
                .Select(entry => entry.Id),
        ];

        // The only gate between a malformed table id and a folder name under the backup root; an invalid id
        // contributes to no hit and no reported skip.
        List<KnownGame> eligible = [.. table.Where(entry => !shared.Contains(entry.SaveDirTemplate) && GameId.IsValid(entry.Id))];

        HashSet<string> knownIds = new(catalog.Select(game => game.Id), StringComparer.OrdinalIgnoreCase);
        HashSet<string> knownPaths = new(WindowsPathComparer.Instance);
        foreach (CatalogGame game in catalog)
        {
            // A catalog entry whose own template does not resolve can still suppress by id, never by path.
            Result<string> resolved = _paths.Resolve(game.SaveDirTemplate, null);
            if (resolved.IsSuccess)
            {
                knownPaths.Add(WithoutTrailingSeparator(resolved.Value!));
            }
        }

        List<(KnownGame Entry, string Path)> toProbe = [];
        int skippedAlreadyKnown = 0;
        foreach (KnownGame entry in eligible)
        {
            Result<string> resolved = _paths.Resolve(entry.SaveDirTemplate, null);
            if (!resolved.IsSuccess)
            {
                continue;
            }

            if (knownIds.Contains(entry.Id) || knownPaths.Contains(WithoutTrailingSeparator(resolved.Value!)))
            {
                skippedAlreadyKnown++;
                continue;
            }

            toProbe.Add((entry, resolved.Value!));
        }

        ConcurrentBag<ScanHit> hits = [];

        // The walks run at once. Counting and reporting under one lock is what keeps the reports in order:
        // with interlocked counters alone, a walk could report after one that counted later.
        Lock gate = new();
        int walked = 0;
        int found = 0;
        void Report(string current, int ended, int hit)
        {
            lock (gate)
            {
                walked += ended;
                found += hit;
                if (!ct.IsCancellationRequested)
                {
                    progress?.Report(new ScanProgress(walked, toProbe.Count, found, current));
                }
            }
        }

        await Parallel.ForEachAsync(
            toProbe,
            new ParallelOptions { MaxDegreeOfParallelism = MaxDegreeOfParallelism, CancellationToken = ct },
            async (item, token) =>
            {
                Report(item.Entry.DisplayName, 0, 0);
                WalkResult walk = await _saveFolders.WalkAsync(item.Path, token).ConfigureAwait(false);
                IReadOnlyList<FileEntry> files = walk.Snapshot.Files;
                if (files.Count > 0)
                {
                    hits.Add(new ScanHit(
                        item.Entry.Id,
                        item.Entry.DisplayName,
                        item.Path,
                        files.Count,
                        files.Sum(file => file.Length),
                        files.Max(file => file.LastWriteUtc)));
                }

                Report(item.Entry.DisplayName, 1, files.Count > 0 ? 1 : 0);
            }).ConfigureAwait(false);

        // A bag yields in completion order, which varies run to run; the sort is what makes the window's row order stable.
        List<ScanHit> sorted =
        [
            .. hits
                .OrderBy(hit => hit.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(hit => hit.GameId, StringComparer.Ordinal),
        ];
        return new ScanResult(sorted, skippedShared, skippedAlreadyKnown);
    }

    // A drive root keeps its separator: "E:" would name the current folder on that drive.
    private static string WithoutTrailingSeparator(string path) =>
        Path.EndsInDirectorySeparator(path) && path.Length != Path.GetPathRoot(path)?.Length
            ? Path.TrimEndingDirectorySeparator(path)
            : path;
}
