using System.IO.Enumeration;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Backup;

/// <summary>What a listing found.</summary>
/// <param name="Readable">
/// False when the archive folder exists but cannot be listed, so "no backups" is never claimed about a
/// folder nobody looked into (BHV-BACKUP-033). A missing folder is readable and empty.
/// </param>
/// <param name="Archives">The archives, newest first.</param>
public sealed record ArchiveListing(bool Readable, IReadOnlyList<StoredArchive> Archives);

/// <summary>
/// Finds a game's archives, reads their manifests and deletes them: the one place the engine learns
/// what the backup folder holds (BAK-11). Built once inside <see cref="EngineServices.Create"/>.
/// </summary>
/// <remarks>
/// Every archive v1 could list is listed here with no migration: a plain name, <c>-partial</c>, a v1
/// <c>-pre-restore</c> name and a hand-renamed <c>.zip</c>, whose time falls back to the file's
/// last-write time. A listing reads the folder and never opens an archive, so an archive another program
/// holds open is still listed, and it creates nothing.
/// </remarks>
public sealed class ArchiveStore
{
    private const string Extension = ".zip";

    private static readonly EnumerationOptions ListEverything = new()
    {
        AttributesToSkip = 0,
        IgnoreInaccessible = false,
        RecurseSubdirectories = false,
    };

    private readonly IFileOperations _files;
    private readonly TimeProvider _clock;

    internal ArchiveStore(IFileOperations files, TimeProvider clock)
    {
        _files = files;
        _clock = clock;
    }

    private readonly record struct Listed(string Name, string FullPath, long Length, DateTime LastWriteUtc);

    /// <summary>
    /// Lists the <c>*.zip</c> files directly in <c>&lt;backupRoot&gt;/&lt;id&gt;</c>, newest first. A folder
    /// that is missing, or a null or blank root, lists as readable and empty; a folder that cannot be
    /// listed is reported unreadable, never as "no backups". It never throws, creates nothing and
    /// opens no archive.
    /// </summary>
    /// <remarks>
    /// Only regular files whose name ends in <c>.zip</c> are listed, so <c>x.zip.tmp</c>, other extensions
    /// and a folder named like an archive never are (BHV-BACKUP-025). Order is newest first by the time
    /// shown (the name's stamp, otherwise the last-write time); within one time, two parsed names order
    /// by <see cref="ArchiveNameComparer"/> (sequence as a number) and the rest by path, descending without
    /// regard to case, as v1 ordered them (BHV-BACKUP-024).
    /// </remarks>
    /// <param name="backupRoot">The expanded backup root, or null when none is configured.</param>
    /// <param name="game">The game whose folder is listed.</param>
    public ArchiveListing List(string? backupRoot, GameId game)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (string.IsNullOrWhiteSpace(backupRoot))
        {
            return new ArchiveListing(true, []);
        }

        try
        {
            // Composed exactly as the writer composes the archive folder, so the two cannot drift apart.
            string folder = Path.Combine(backupRoot, game.Value);
            if (!Directory.Exists(folder))
            {
                return new ArchiveListing(true, []);
            }

            FileSystemEnumerable<Listed> listing = new(
                folder,
                static (ref FileSystemEntry entry) => new Listed(
                    entry.FileName.ToString(),
                    entry.ToFullPath(),
                    entry.Length,
                    entry.LastWriteTimeUtc.UtcDateTime),
                ListEverything)
            {
                ShouldIncludePredicate = static (ref FileSystemEntry entry) =>
                    !entry.IsDirectory && entry.FileName.EndsWith(Extension, StringComparison.OrdinalIgnoreCase),
            };

            List<StoredArchive> archives = [.. listing.Select(listed => ToArchive(game, listed))];
            archives.Sort(static (a, b) => CompareOldestFirst(b, a));
            return new ArchiveListing(true, archives);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // A read-only query has no channel for an error but the flag: "cannot look" is not "none yet".
            return new ArchiveListing(false, []);
        }
    }

    /// <summary>
    /// Whether a directory exists at <paramref name="backupRoot"/>. A bare existence probe: it creates
    /// nothing, so drawing a status row never makes a folder for every game (BHV-BACKUP-104). Any failure
    /// answers false.
    /// </summary>
    /// <param name="backupRoot">The expanded backup root, or null when none is configured.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "A public service member, kept on the instance so every caller reaches the engine through EngineServices.Archives like every other service.")]
    public bool IsRootReachable(string? backupRoot)
    {
        if (string.IsNullOrWhiteSpace(backupRoot))
        {
            return false;
        }

        try
        {
            return Directory.Exists(backupRoot);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Reads the manifest of <paramref name="archive"/> (scaffold: always corrupt).</summary>
    public Task<Result<Manifest?>> ReadManifestAsync(StoredArchive archive, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(archive);
        _ = _files;
        return Task.FromResult(Result.Fail<Manifest?>(OperationError.Of(ErrorCode.ArchiveCorrupt, archive.FullPath)));
    }

    private StoredArchive ToArchive(GameId game, Listed listed)
    {
        TimeZoneInfo zone = _clock.LocalTimeZone;
        if (ArchiveName.Parse(listed.Name) is { } name)
        {
            return new StoredArchive(
                game,
                listed.Name,
                listed.FullPath,
                name,
                name.TakenAt,
                ArchiveInstant.FromLocalStamp(name.TakenAt, zone),
                name.Kind,
                name.IsLegacySafetyCopy,
                listed.Length);
        }

        // A name this app does not write (a hand-renamed or hand-copied file) stays listed on its write time.
        return new StoredArchive(
            game,
            listed.Name,
            listed.FullPath,
            null,
            TimeZoneInfo.ConvertTimeFromUtc(listed.LastWriteUtc, zone),
            new DateTimeOffset(listed.LastWriteUtc, TimeSpan.Zero),
            ArchiveKind.Complete,
            false,
            listed.Length);
    }

    // A total order: the time shown, then two parsed names by the comparer, a parsed name over an unparsed
    // one, and two unparsed names by path. Mixing the comparer with a path tie-break pairwise would not be
    // transitive, so the three cases are kept apart.
    private static int CompareOldestFirst(StoredArchive a, StoredArchive b)
    {
        int byTime = a.TakenAt.CompareTo(b.TakenAt);
        if (byTime != 0)
        {
            return byTime;
        }

        if (a.Name is not null && b.Name is not null)
        {
            return ArchiveNameComparer.Instance.Compare(a.Name, b.Name);
        }

        if (a.Name is not null || b.Name is not null)
        {
            return a.Name is not null ? 1 : -1;
        }

        return StringComparer.OrdinalIgnoreCase.Compare(a.FullPath, b.FullPath);
    }
}
