using System.Buffers;
using System.Collections.Concurrent;
using System.IO.Compression;
using System.IO.Enumeration;
using System.Text;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Restore;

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
/// last-write time. A listing reads the folder and creates nothing. It opens an archive only to settle an order the
/// names and the file times disagree about, and an archive that cannot be opened is still listed.
/// </remarks>
public sealed class ArchiveStore
{
    private const string Extension = ".zip";
    // The one spelling of the staging suffix: the writer and the relocator name their staging files with it and
    // the sweep matches on it, so the three cannot drift apart and leave files nothing removes.
    internal const string StagingSuffix = ".zip.tmp";
    private const string ReservedFolderName = ".savegamebunker";
    private const string ManifestEntryName = ReservedFolderName + "/manifest.json";
    private const int CopyBufferSize = 81920;

    // Explicit, because an entry without the UTF-8 flag is otherwise read in the machine's code page (RESEARCH F10).
    private static readonly Encoding EntryNames = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private static readonly EnumerationOptions ListEverything = new()
    {
        AttributesToSkip = 0,
        IgnoreInaccessible = false,
        RecurseSubdirectories = false,
    };

    // How far a name's stamp may lie from the file time, or ahead of the clock, before it is more than a zone or a slow backup.
    private static readonly TimeSpan OneDay = TimeSpan.FromDays(1);

    // An online-only file of a sync client: opening it would download it. The two recall flags have no name in FileAttributes.
    private const FileAttributes OnlineOnly = FileAttributes.Offline | (FileAttributes)0x40000 | (FileAttributes)0x400000;

    private readonly IFileOperations _files;
    private readonly TimeProvider _clock;

    // What the manifests of archives with a disputed order said (null: a legacy archive has none), so each file is opened once per session.
    private readonly ConcurrentDictionary<(string Path, long Length, DateTime LastWriteUtc), DateTime?> _created = new();

    internal ArchiveStore(IFileOperations files, TimeProvider clock)
    {
        _files = files;
        _clock = clock;
    }

    private readonly record struct Listed(string Name, string FullPath, long Length, DateTime LastWriteUtc, FileAttributes Attributes);

    /// <summary>
    /// A new hidden staging path in <paramref name="archiveFolder"/>, <c>.&lt;guid&gt;.zip.tmp</c>: never listed
    /// as an archive and always matched by <see cref="SweepStagingAsync"/>.
    /// </summary>
    /// <param name="archiveFolder">The folder the archive is being written into.</param>
    internal static string NewStagingPath(string archiveFolder) =>
        Path.Combine(archiveFolder, "." + Guid.NewGuid().ToString("N") + StagingSuffix);

    /// <summary>
    /// Lists the <c>*.zip</c> files directly in <c>&lt;backupRoot&gt;/&lt;id&gt;</c>, newest first. A folder
    /// that is missing, or a null or blank root, lists as readable and empty; a folder that cannot be
    /// listed is reported unreadable, never as "no backups". It never throws and creates nothing.
    /// </summary>
    /// <remarks>
    /// Only regular files whose name ends in <c>.zip</c> are listed, so <c>x.zip.tmp</c>, other extensions
    /// and a folder named like an archive never are (BHV-BACKUP-025). Order is newest first. The file's last-write
    /// time in UTC and the name's stamp normally agree, and then no archive is opened. They disagree after a zone
    /// change or the repeated hour of daylight saving time (the stamp is wrong) and after a sync client, an unpacked copy or
    /// a new PC reset the file times (the file time is wrong). Only for the archives whose two orders disagree, the name's stamp
    /// decides when it lies more than a day from the file time, and otherwise the manifest's <c>createdUtc</c>, or the file
    /// time where there is no readable manifest or its list does not fit the archive (BHV-BACKUP-334, 364). An archive dated more than a day after the
    /// clock was made while the clock was wrong and comes last (BHV-BACKUP-356). Within one write time the time
    /// shown (the name's stamp, otherwise the local write time) decides, then two parsed names order by
    /// <see cref="ArchiveNameComparer"/> (sequence as a number) and the rest by path, descending without
    /// regard to case, as v1 ordered equal stamps (BHV-BACKUP-024). Every "newest archive" reader (reuse,
    /// status baseline, the legacy rule) takes the first entry of this order.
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
                    entry.LastWriteTimeUtc.UtcDateTime,
                    entry.Attributes),
                ListEverything)
            {
                ShouldIncludePredicate = static (ref FileSystemEntry entry) =>
                    !entry.IsDirectory && entry.FileName.EndsWith(Extension, StringComparison.OrdinalIgnoreCase),
            };

            List<(StoredArchive Archive, Listed File)> archives = [.. listing.Select(listed => (ToArchive(game, listed), listed))];
            archives.Sort(static (a, b) => CompareOldestFirst((a.Archive, a.File.LastWriteUtc), (b.Archive, b.File.LastWriteUtc)));
            SettleDisputed(archives);
            archives.Reverse();

            // A backup made while the clock ran ahead must not stay "the newest" until that date has passed. The order is stable.
            DateTimeOffset now = _clock.GetUtcNow();
            return new ArchiveListing(true, [.. archives.Select(entry => entry.Archive).OrderBy(archive => IsDatedAhead(archive, now))]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // A read-only query has no channel for an error but the flag: "cannot look" is not "none yet".
            return new ArchiveListing(false, []);
        }
    }

    /// <summary>
    /// True for an archive dated more than a day after <paramref name="now"/>: it was made while the clock was wrong, and a
    /// listing puts it last (BHV-BACKUP-356).
    /// </summary>
    /// <param name="archive">The archive from a listing.</param>
    /// <param name="now">The current time.</param>
    public static bool IsDatedAhead(StoredArchive archive, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(archive);
        return archive.Instant > now + OneDay;
    }

    // Takes the archives oldest first by file time and puts right those whose name stamps say another order. An archive with only
    // earlier stamps before it and only later ones after it is where both orders want it, so nothing has to move across it, and
    // the runs between such archives are settled one by one.
    private void SettleDisputed(List<(StoredArchive Archive, Listed File)> oldestFirst)
    {
        int count = oldestFirst.Count;
        DateTime[] earliestAfter = new DateTime[count + 1];
        earliestAfter[count] = DateTime.MaxValue;
        for (int i = count - 1; i >= 0; i--)
        {
            DateTime stamp = oldestFirst[i].Archive.TakenAt;
            earliestAfter[i] = stamp < earliestAfter[i + 1] ? stamp : earliestAfter[i + 1];
        }

        DateTime latestBefore = DateTime.MinValue;
        int start = 0;
        for (int i = 0; i <= count; i++)
        {
            bool disputed = false;
            if (i < count)
            {
                DateTime stamp = oldestFirst[i].Archive.TakenAt;
                disputed = stamp < latestBefore || stamp > earliestAfter[i + 1];
                latestBefore = stamp > latestBefore ? stamp : latestBefore;
            }

            if (disputed)
            {
                continue;
            }

            if (i - start > 1)
            {
                List<(StoredArchive Archive, Listed File)> run = [.. oldestFirst.GetRange(start, i - start).OrderBy(entry => MadeAt(entry.Archive, entry.File))];
                for (int k = 0; k < run.Count; k++)
                {
                    oldestFirst[start + k] = run[k];
                }
            }

            start = i + 1;
        }
    }

    private DateTime MadeAt(StoredArchive archive, Listed file)
    {
        // More than a day apart is no zone and no repeated hour: the file time was reset, and the stamp is right to the hour. The
        // archive stays closed, because after a sync or a move to a new PC this is every archive, at every start.
        DateTime stamp = archive.Instant.UtcDateTime;
        if ((stamp - file.LastWriteUtc).Duration() > OneDay)
        {
            return stamp;
        }

        // Synchronous like the listing, which never runs on the UI thread.
        return ReadCreatedUtcAsync(file).GetAwaiter().GetResult() ?? file.LastWriteUtc;
    }

    // The manifest's creation time, or null when there is none to be had now. One attempt with no wait: a held archive must not
    // hold up the list. Only a real answer is remembered. A list that does not fit its archive is about another backup (a v1
    // backup over restored saves, D-04), so its time says nothing about this one: the answer is "none".
    private async Task<DateTime?> ReadCreatedUtcAsync(Listed file)
    {
        (string, long, DateTime) key = (file.FullPath, file.Length, file.LastWriteUtc);
        if (_created.TryGetValue(key, out DateTime? known))
        {
            return known;
        }

        if ((file.Attributes & OnlineOnly) != 0)
        {
            return null;
        }

        try
        {
            Stream stream = await _files.OpenSharedReadAsync(file.FullPath, CancellationToken.None).ConfigureAwait(false);
            await using (stream.ConfigureAwait(false))
            {
                ZipArchive zip = await ZipArchive.CreateAsync(stream, ZipArchiveMode.Read, leaveOpen: false, EntryNames, CancellationToken.None).ConfigureAwait(false);
                await using (zip.ConfigureAwait(false))
                {
                    Result<Manifest?> read = await ReadManifestEntryAsync(zip, file.FullPath, CancellationToken.None).ConfigureAwait(false);
                    if (!read.IsSuccess)
                    {
                        return null;
                    }

                    DateTime? made = read.Value is { } manifest && RestoreArchiveInspector.ListMismatch(zip, manifest, file.FullPath) is null
                        ? manifest.CreatedUtc
                        : null;
                    _created[key] = made;
                    return made;
                }
            }
        }
        catch (Exception ex) when (ArchiveOpener.IsDamagedZip(ex) || ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    private static readonly SearchValues<char> HexDigits = SearchValues.Create("0123456789abcdefABCDEF");

    // Exactly what NewStagingPath makes: a dot, 32 hex digits (Guid "N"), the staging suffix. Anything else that
    // ends in ".zip.tmp" belongs to someone else (another archiver, the user), and the backup folder is theirs.
    private static bool IsEngineStagingName(string fileName) =>
        fileName.Length == 1 + 32 + StagingSuffix.Length
        && fileName[0] == '.'
        && fileName.EndsWith(StagingSuffix, StringComparison.OrdinalIgnoreCase)
        && fileName.AsSpan(1, 32).IndexOfAnyExcept(HexDigits) < 0;

    /// <summary>
    /// Deletes the staging files directly in <paramref name="archiveFolder"/> that a killed backup left behind
    /// (BHV-BACKUP-018): exactly the names <see cref="NewStagingPath"/> makes, <c>.&lt;32 hex digits&gt;.zip.tmp</c>
    /// (BHV-BACKUP-343). Only that folder is looked at, so another game's folder, a finished archive, a folder and
    /// any other <c>*.zip.tmp</c> file (read-only or not) are never touched. A missing folder is nothing to sweep;
    /// a file that vanished or is held by another process is skipped, because the next run sweeps it again and a
    /// stale file never blocks a backup.
    /// </summary>
    /// <param name="archiveFolder">A game's archive folder, <c>&lt;backupRoot&gt;/&lt;id&gt;</c>.</param>
    /// <param name="ct">Cancels the sweep between two files.</param>
    internal async Task SweepStagingAsync(string archiveFolder, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(archiveFolder);
        List<string> stale;
        try
        {
            if (!Directory.Exists(archiveFolder))
            {
                return;
            }

            // The name is checked again because a Windows wildcard also matches on the 8.3 short name, and because
            // a foreign "*.zip.tmp" in a folder the user chose is not ours to delete.
            stale =
            [
                .. Directory.EnumerateFiles(archiveFolder, "*" + StagingSuffix)
                    .Where(path => IsEngineStagingName(Path.GetFileName(path))),
            ];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return;
        }

        foreach (string path in stale)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await _files.DeleteFileAsync(path, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Held open or already gone: leave it, the next backup sweeps again.
            }
        }
    }

    /// <summary>
    /// Whether a directory exists at <paramref name="backupRoot"/>: true exactly when <see cref="ProbeRoot"/> says
    /// <see cref="BackupRootPresence.Available"/>, so the two cannot disagree. A bare existence probe: it creates
    /// nothing, so drawing a status row never makes a folder for every game (BHV-BACKUP-104). Any failure answers false.
    /// </summary>
    /// <param name="backupRoot">The expanded backup root, or null when none is configured.</param>
    public bool IsRootReachable(string? backupRoot) => ProbeRoot(backupRoot) == BackupRootPresence.Available;

    /// <summary>
    /// Tells a backup root that is not configured, one that is there, a folder that is missing on a volume that is
    /// connected, and a volume that is not connected apart (R2-IN-04, PA-14). It creates nothing and throws for no path
    /// text, so a status row can ask it for every game.
    /// </summary>
    /// <remarks>
    /// The rule is two existence checks: the folder, and when it is absent, the root of its path (the drive, the share or
    /// <c>/</c>). A path without a root, and any failure of the checks that <c>Directory.Exists</c> can raise, count as the
    /// volume being offline.
    /// <para>
    /// Two limits. Access denied has no answer of its own, because <c>Directory.Exists</c> does not throw for it: a folder
    /// that denies access is available while its parent can be listed, and a folder below one that cannot be read counts as
    /// missing (measured on Windows, 2026-12-17). And another disk mounted under the same drive letter looks like a missing
    /// folder, not like an offline volume, which is why the status verdict stays
    /// <see cref="StatusVerdictKind.BackupFolderNotAvailable"/> and only the App's wording and its Back up button use the
    /// difference.
    /// </para>
    /// </remarks>
    /// <param name="backupRoot">The expanded backup root, or null when none is configured.</param>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "A public service member, kept on the instance so every caller reaches the engine through EngineServices.Archives like every other service.")]
    public BackupRootPresence ProbeRoot(string? backupRoot)
    {
        if (string.IsNullOrWhiteSpace(backupRoot))
        {
            return BackupRootPresence.NotConfigured;
        }

        try
        {
            if (Directory.Exists(backupRoot))
            {
                return BackupRootPresence.Available;
            }

            string? volume = Path.GetPathRoot(backupRoot);
            return !string.IsNullOrEmpty(volume) && Directory.Exists(volume)
                ? BackupRootPresence.FolderMissing
                : BackupRootPresence.VolumeOffline;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return BackupRootPresence.VolumeOffline;
        }
    }

    /// <summary>
    /// Reads the manifest of <paramref name="archive"/>: null for a legacy archive (no reserved entry), the
    /// parsed <see cref="Manifest"/> for a v2 archive, and a refusal for anything in between.
    /// </summary>
    /// <remarks>
    /// An archive that carries the reserved folder in any spelling, with a manifest that is missing,
    /// duplicated, oversized or broken, is <see cref="ErrorCode.ArchiveManifestInvalid"/> and is never read
    /// as a legacy archive (C1, T-04-10): a damaged v2 archive must not pass as a v1 one that restore
    /// would trust without a manifest. The entry is read through a bounded copy that stops at
    /// <see cref="Manifest.MaxBytes"/> plus one byte whatever the header claims (T-04-11). Entry names are
    /// read as UTF-8 without a byte order mark, never the machine's code page (RESEARCH F10), so the
    /// result does not depend on the machine's locale. Never throws for a file problem; a cancel is
    /// reported as cancelled.
    /// </remarks>
    /// <param name="archive">The archive from <see cref="List"/>.</param>
    /// <param name="ct">Cancels the open, the retry delay and the read.</param>
    public Task<Result<Manifest?>> ReadManifestAsync(StoredArchive archive, CancellationToken ct) =>
        ReadManifestAsync(archive, mustFit: false, ct);

    /// <summary>
    /// <see cref="ReadManifestAsync(StoredArchive, CancellationToken)"/> for the status check and the reuse decision of a backup: a list
    /// that does not fit its own archive is refused as <see cref="ErrorCode.ArchiveCorrupt"/>, because saves equal to such a list may be held by
    /// no archive (D-04, <see cref="RestoreArchiveInspector.ListMismatch"/>). One open, the central directory and the
    /// manifest entry; no other entry is read.
    /// </summary>
    /// <param name="archive">The archive from <see cref="List"/>.</param>
    /// <param name="ct">Cancels the open, the retry delay and the read.</param>
    internal Task<Result<Manifest?>> ReadFittingManifestAsync(StoredArchive archive, CancellationToken ct) =>
        ReadManifestAsync(archive, mustFit: true, ct);

    private async Task<Result<Manifest?>> ReadManifestAsync(StoredArchive archive, bool mustFit, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(archive);
        string path = archive.FullPath;
        try
        {
            Result<Stream> opened = await ArchiveOpener.OpenAsync(_files, _clock, path, ct).ConfigureAwait(false);
            if (!opened.IsSuccess)
            {
                return Result.Fail<Manifest?>(opened.Error!);
            }

            Stream stream = opened.Value!;
            await using (stream.ConfigureAwait(false))
            {
                ZipArchive zip = await ZipArchive.CreateAsync(stream, ZipArchiveMode.Read, leaveOpen: false, EntryNames, ct).ConfigureAwait(false);
                await using (zip.ConfigureAwait(false))
                {
                    Result<Manifest?> read = await ReadManifestEntryAsync(zip, path, ct).ConfigureAwait(false);
                    return mustFit && read.Value is { } manifest && RestoreArchiveInspector.ListMismatch(zip, manifest, path) is { } mismatch
                        ? Result.Fail<Manifest?>(mismatch)
                        : read;
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return Result.Cancelled<Manifest?>();
        }
        catch (Exception ex) when (ArchiveOpener.IsDamagedZip(ex))
        {
            // The same filter as the verifier, so a truncated archive reads as corrupt here too.
            return Result.Fail<Manifest?>(OperationError.Of(ErrorCode.ArchiveCorrupt, path).WithDetail(ex.Message));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Result.Fail<Manifest?>(ArchiveOpener.ToError(path, ex));
        }
    }

    /// <summary>
    /// Deletes exactly the one archive file at <paramref name="archivePath"/> through the file seam, never a
    /// folder and never recursively (BHV-ROBUST-012). A blank path, a path whose name does not end in
    /// <c>.zip</c> (ignoring case, as the listing does; BHV-BACKUP-338) or a path with no file is
    /// <see cref="ErrorCode.ArchiveNotFound"/>: a row the user confirmed deleting that has vanished is
    /// named, not reported as a success. A sharing violation or another I/O error is
    /// <see cref="ErrorCode.ArchiveLocked"/> and access denied is <see cref="ErrorCode.ArchiveUnreadable"/>;
    /// the file is kept. Never throws for a file problem.
    /// </summary>
    /// <remarks>
    /// The store adds no retry of its own, so a held archive fails promptly (BHV-ROBUST-013); only the
    /// seam's own bounded wait applies. The path is one the listing returned, as in v1 (T-04-13). A read-only
    /// archive is deleted like any other: the file seam clears the flag, and the caller's confirmation covers it.
    /// </remarks>
    /// <param name="archivePath">The archive to delete.</param>
    /// <param name="ct">Cancels the delete.</param>
    public async Task<Result<string>> DeleteAsync(string? archivePath, CancellationToken ct)
    {
        // File.Exists never throws and is false for a folder, so a folder named like an archive is never touched.
        // The extension is the listing's own rule, so a path that is not an archive file is not found as one.
        if (string.IsNullOrWhiteSpace(archivePath)
            || !archivePath.EndsWith(Extension, StringComparison.OrdinalIgnoreCase)
            || !File.Exists(archivePath))
        {
            return Result.Fail<string>(OperationError.Of(ErrorCode.ArchiveNotFound, archivePath ?? string.Empty));
        }

        try
        {
            await _files.DeleteFileAsync(archivePath, ct).ConfigureAwait(false);
            return Result.Ok(archivePath);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return Result.Cancelled<string>();
        }
        catch (UnauthorizedAccessException ex)
        {
            return Result.Fail<string>(OperationError.Of(ErrorCode.ArchiveUnreadable, archivePath).WithDetail(ex.Message));
        }
        catch (IOException ex)
        {
            return Result.Fail<string>(OperationError.Of(ErrorCode.ArchiveLocked, archivePath).WithDetail(ex.Message));
        }
    }

    // Internal so ArchiveVerifier reads the manifest of an archive it has already opened with the same fail-closed rule.
    internal static async Task<Result<Manifest?>> ReadManifestEntryAsync(ZipArchive zip, string path, CancellationToken ct)
    {
        bool reserved = false;
        ZipArchiveEntry? manifestEntry = null;
        int manifests = 0;
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            string name = entry.FullName.Replace('\\', '/');
            if (!IsUnderReservedFolder(name))
            {
                continue;
            }

            reserved = true;
            if (WindowsPathComparer.Instance.Equals(name, ManifestEntryName))
            {
                manifestEntry = entry;
                manifests++;
            }
        }

        if (!reserved)
        {
            return Result.Ok<Manifest?>(null);
        }

        if (manifestEntry is null || manifests != 1)
        {
            return Invalid(path, manifests == 0 ? "The reserved folder holds no manifest." : "The reserved folder holds more than one manifest.");
        }

        if (manifestEntry.Length > Manifest.MaxBytes)
        {
            return Invalid(path, "The manifest is larger than the size limit.");
        }

        byte[]? bytes = await ReadBoundedAsync(manifestEntry, ct).ConfigureAwait(false);
        if (bytes is null)
        {
            return Invalid(path, "The manifest is larger than the size limit.");
        }

        Result<Manifest> parsed = ManifestJson.Parse(bytes, path);
        return parsed.IsSuccess ? Result.Ok<Manifest?>(parsed.Value) : Result.Fail<Manifest?>(parsed.Error!);
    }

    // The first segment of the entry name, with the trailing dots and spaces Windows strips, is the reserved name.
    private static bool IsUnderReservedFolder(string name)
    {
        int cut = name.IndexOf('/', StringComparison.Ordinal);
        string first = (cut < 0 ? name : name[..cut]).TrimEnd('.', ' ');
        return WindowsPathComparer.Instance.Equals(first, ReservedFolderName);
    }

    // The entry's header can claim any length, so the copy itself is bounded; null means the limit was passed.
    private static async Task<byte[]?> ReadBoundedAsync(ZipArchiveEntry entry, CancellationToken ct)
    {
        Stream source = await entry.OpenAsync(ct).ConfigureAwait(false);
        await using (source.ConfigureAwait(false))
        {
            using MemoryStream buffer = new();
            byte[] chunk = new byte[CopyBufferSize];
            long total = 0;
            while (true)
            {
                int read = await source.ReadAsync(chunk, ct).ConfigureAwait(false);
                if (read == 0)
                {
                    return buffer.ToArray();
                }

                total += read;
                if (total > Manifest.MaxBytes)
                {
                    return null;
                }

                await buffer.WriteAsync(chunk.AsMemory(0, read), ct).ConfigureAwait(false);
            }
        }
    }

    private static Result<Manifest?> Invalid(string path, string reason) =>
        Result.Fail<Manifest?>(OperationError.Of(ErrorCode.ArchiveManifestInvalid, path).WithDetail(reason));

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

    // A total order: the last-write time, then the time shown, then two parsed names by the comparer, a parsed
    // name over an unparsed one, and two unparsed names by path. Mixing the comparer with a path tie-break
    // pairwise would not be transitive, so the three cases are kept apart.
    private static int CompareOldestFirst((StoredArchive Archive, DateTime LastWriteUtc) left, (StoredArchive Archive, DateTime LastWriteUtc) right)
    {
        int byWrite = left.LastWriteUtc.CompareTo(right.LastWriteUtc);
        if (byWrite != 0)
        {
            return byWrite;
        }

        StoredArchive a = left.Archive;
        StoredArchive b = right.Archive;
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
