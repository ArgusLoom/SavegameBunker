using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.IO;

/// <summary>
/// The real <see cref="IFileOperations"/>: the one Core file that may call the filesystem and ZIP
/// mutation APIs the ban lists forbid everywhere else (ARCH-04). Its RS0030 exemption in
/// <c>src/.editorconfig</c> is scoped to exactly this file and pinned by an allowlist test.
/// </summary>
/// <remarks>
/// Members that wrap a synchronous BCL call run it on the thread pool through <c>Task.Run</c>, the
/// honest wrapper for an API without an async form. Every error surfaces as the BCL exception; the
/// service that called knows what it means (see <see cref="IFileOperations"/>).
/// </remarks>
public sealed class PhysicalFileOperations : IFileOperations
{
    /// <summary>
    /// How often a lock-tolerant call (move, delete) tries before the original exception propagates.
    /// One logical call stays one counted index however many attempts it takes.
    /// </summary>
    internal const int MaxAttempts = 5;

    /// <summary>The pause between two attempts, on the injected <see cref="TimeProvider"/>.</summary>
    internal static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(200);

    /// <summary>
    /// The HResults that count as a transient lock for every operation except a folder move:
    /// ERROR_SHARING_VIOLATION and ERROR_LOCK_VIOLATION, compared as whole values. Anything else fails at once,
    /// so a missing folder or a denied access never waits (T-02-25).
    /// </summary>
    /// <remarks>
    /// A folder move has its own, wider set (<see cref="FolderMoveLockCodes"/>); widening this one would make a
    /// denied file delete wait for nothing (RST-12, D-03).
    /// </remarks>
    internal static readonly IReadOnlySet<int> TransientLockHResults = new HashSet<int>
    {
        unchecked((int)0x80070020),
        unchecked((int)0x80070021),
    };

    /// <summary>
    /// The Win32 error codes (the low 16 bits of an HResult) that make a folder move worth another try:
    /// ERROR_ACCESS_DENIED 0x0005, ERROR_SHARING_VIOLATION 0x0020 and ERROR_LOCK_VIOLATION 0x0021.
    /// </summary>
    /// <remarks>
    /// Spike E3/E4 and the windows-latest probe of plan 05-01 (<c>RestoreSwapHResultProbeTests</c>,
    /// BHV-RESTORE-048) measured that a file held open inside the folder, a scanner included, fails the move with
    /// <see cref="IOException"/> 0x80070005 and a process working directory inside it with 0x80070020. A lasting ACL
    /// denial ends in the same 0x80070005, so it is retried like a held file and costs about 0.8 s before it is
    /// reported (T-05-09, accepted). An existing target (0x800700B7) is not a lock and fails at once.
    /// </remarks>
    internal static readonly IReadOnlySet<int> FolderMoveLockCodes = new HashSet<int> { 0x0005, 0x0020, 0x0021 };

    // ReplaceFile's own codes, the low 16 bits of an HResult: 1175 leaves both files as they were, 1176 has removed the target already.
    private const int UnableToRemoveReplaced = 1175;
    private const int UnableToMoveReplacement = 1176;

    private const int BufferSize = 81920;

    // \r\n always, never Environment.NewLine: a log reads the same on every host.
    private const string LineBreak = "\r\n";

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    // Entry names are written and read as UTF-8 without a byte order mark, never the machine's code page: with a
    // null encoding an entry that lacks the UTF-8 flag is decoded through the current code page, so one archive would
    // read differently on two machines (RESEARCH F10).
    private static readonly UTF8Encoding ZipNameEncoding = new(encoderShouldEmitUTF8Identifier: false);

    // The DOS time range of a ZIP entry: 1980-01-01 to 2107-12-31, with a 2-second floor.
    private static readonly DateTime ZipMinimum = new(1980, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
    private static readonly DateTime ZipMaximum = new(2107, 12, 31, 23, 59, 58, DateTimeKind.Unspecified);

    private readonly TimeProvider _timeProvider;

    /// <summary>Creates the implementation; <paramref name="timeProvider"/> drives the retry delay of the lock-tolerant members.</summary>
    public PhysicalFileOperations(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public Task CreateDirectoryAsync(string path, CancellationToken cancellationToken) =>
        Task.Run(() => Directory.CreateDirectory(path), cancellationToken);

    /// <inheritdoc />
    public async Task WriteNewAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous);
        await using (stream.ConfigureAwait(false))
        {
            await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task WriteDurableAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        FileStream stream = new(path, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous);
        await using (stream.ConfigureAwait(false))
        {
            await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
            await FlushToDiskAsync(stream, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// A sync client or a virus scanner that holds one of the two files for a moment is waited for, as in a move or a delete.
    /// </remarks>
    public Task ReplaceFileAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
        RetryOnLockAsync(
            ReplaceStep(
                () => File.Replace(sourcePath, targetPath, destinationBackupFileName: null),
                () => File.Move(sourcePath, targetPath, overwrite: false)),
            exception => IsTransientLock(exception) || (exception.HResult & 0xFFFF) is UnableToRemoveReplaced or UnableToMoveReplacement,
            cancellationToken);

    /// <summary>
    /// One try of a replace. Windows can remove the target and then fail to give the source its name (1176); the target is gone then, so
    /// <paramref name="finish"/> moves the source into place, in this try or, when that fails too, in the next one.
    /// </summary>
    internal static Action ReplaceStep(Action replace, Action finish)
    {
        bool targetGone = false;
        return () =>
        {
            if (!targetGone)
            {
                try
                {
                    replace();
                    return;
                }
                catch (IOException exception) when ((exception.HResult & 0xFFFF) == UnableToMoveReplacement)
                {
                    targetGone = true;
                }
            }

            finish();
        };
    }

    /// <inheritdoc />
    /// <remarks>
    /// A sharing violation (a sync client or a virus scanner holding the just-written file) is retried like a delete;
    /// an existing target is not a transient lock and fails at once, so the caller's collision ladder still sees it.
    /// </remarks>
    public Task PublishNewAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
        RetryOnLockAsync(() => File.Move(sourcePath, targetPath, overwrite: false), IsTransientLock, cancellationToken);

    /// <inheritdoc />
    /// <remarks>
    /// Copies in buffer-sized chunks so a cancel takes effect inside a multi-gigabyte copy, not after it (<c>File.Copy</c>
    /// observes the token only before it starts). The target is flushed to disk before its handle closes, so a copy that
    /// is verified and published afterwards cannot be one that only looked complete after a power cut (BHV-BACKUP-348).
    /// The source's last write time and read-only flag carry over, as <c>File.Copy</c> did. A failure or cancel leaves the
    /// partly written target for the caller to delete.
    /// </remarks>
    public async Task CopyNewAsync(string sourcePath, string targetPath, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        // Only the open of the source is retried: once bytes have been written, a repeat would meet its own partial target.
        FileStream? source = null;
        await RetryOnLockAsync(() => source = OpenSharedReadStream(sourcePath), IsTransientLock, cancellationToken).ConfigureAwait(false);
        await using (source!.ConfigureAwait(false))
        {
            FileStream target = new(targetPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous);
            await using (target.ConfigureAwait(false))
            {
                await CopyAsync(source!, target, hash: null, alreadyCopied: 0, progress, cancellationToken).ConfigureAwait(false);
                await FlushToDiskAsync(target, cancellationToken).ConfigureAwait(false);
            }
        }

        FileAttributes attributes = File.GetAttributes(sourcePath);
        File.SetLastWriteTimeUtc(targetPath, File.GetLastWriteTimeUtc(sourcePath));
        if (attributes.HasFlag(FileAttributes.ReadOnly))
        {
            File.SetAttributes(targetPath, File.GetAttributes(targetPath) | FileAttributes.ReadOnly);
        }
    }

    /// <inheritdoc />
    public async Task AppendLineAsync(string path, string line, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(line);
        byte[] bytes = Utf8NoBom.GetBytes(line + LineBreak);
        FileStream stream = new(path, FileMode.Append, FileAccess.Write, FileShare.Read, BufferSize, FileOptions.Asynchronous);
        await using (stream.ConfigureAwait(false))
        {
            await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// A read-only attribute is cleared first, as <see cref="DeleteDirectoryAsync"/> does for the files of a tree:
    /// <see cref="CopyNewAsync"/> carries the flag of a read-only source to its
    /// staging file, and a staging file that cannot be deleted would stay for ever. A delete that then fails puts the
    /// flag back, so a kept file keeps the user's read-only protection.
    /// </remarks>
    public Task DeleteFileAsync(string path, CancellationToken cancellationToken) =>
        RetryOnLockAsync(
            () =>
            {
                try
                {
                    FileAttributes attributes = File.GetAttributes(path);
                    bool cleared = attributes.HasFlag(FileAttributes.ReadOnly) && !attributes.HasFlag(FileAttributes.Directory);
                    if (cleared)
                    {
                        File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
                    }

                    try
                    {
                        File.Delete(path);
                    }
                    catch (Exception ex) when (cleared && ex is not (FileNotFoundException or DirectoryNotFoundException))
                    {
                        // The file is still there: restore the flag before the retry or the caller sees the failure.
                        File.SetAttributes(path, attributes);
                        throw;
                    }
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    // A missing file, or one whose parent folder is missing too, is already deleted: success.
                }
            },
            IsTransientLock,
            cancellationToken);

    /// <inheritdoc />
    /// <remarks>
    /// The only member that retries on <see cref="FolderMoveLockCodes"/>: a held file inside the folder fails the
    /// move with access denied, not with a sharing violation (RST-12, D-03).
    /// </remarks>
    public Task MoveDirectoryAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
        RetryOnLockAsync(() => Directory.Move(sourcePath, targetPath), IsTransientFolderMoveLock, cancellationToken);

    /// <inheritdoc />
    public Task DeleteDirectoryAsync(string path, CancellationToken cancellationToken) =>
        RetryOnLockAsync(() => DeleteTree(path), IsTransientLock, cancellationToken);

    /// <inheritdoc />
    /// <remarks>
    /// A failure or cancellation leaves the partly written staging file behind: the backup engine
    /// removes it with a counted <see cref="DeleteFileAsync"/>, exactly as it would after a crash.
    /// Progress reports the source bytes packed so far, across all entries. A source that cannot be opened
    /// is skipped before its entry is created and reported to the manifest callback; any later failure fails the call.
    /// </remarks>
    public async Task CreateArchiveAsync(string stagingPath, ArchivePayload payload, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payload);
        ValidatePayload(payload);

        FileStream file = new(stagingPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous);
        await using (file.ConfigureAwait(false))
        {
            ZipArchive archive = await ZipArchive.CreateAsync(file, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: ZipNameEncoding, cancellationToken).ConfigureAwait(false);
            await using (archive.ConfigureAwait(false))
            {
                List<PackedEntry> packed = new(payload.Entries.Count);
                List<SkippedEntry> skipped = [];
                long packedBytes = 0;
                foreach (ArchivePayloadEntry entry in payload.Entries)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    (PackedEntry? result, SkippedEntry? skip) = await PackAsync(archive, entry, packedBytes, progress, cancellationToken).ConfigureAwait(false);
                    if (result is null)
                    {
                        skipped.Add(skip!);
                        continue;
                    }

                    packed.Add(result);
                    packedBytes += result.Length;
                }

                foreach (ArchiveEntryPath directory in payload.EmptyDirectories)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ZipArchiveEntry directoryEntry = archive.CreateEntry(DirectoryZipName(directory), CompressionLevel.NoCompression);
                    directoryEntry.LastWriteTime = ToZipTime(payload.ManifestLastWriteUtc);
                }

                cancellationToken.ThrowIfCancellationRequested();
                ReadOnlyMemory<byte> manifest = payload.BuildManifest(packed, skipped);
                ZipArchiveEntry manifestEntry = archive.CreateEntry(ArchivePayload.ManifestEntryName, CompressionLevel.Optimal);
                manifestEntry.LastWriteTime = ToZipTime(payload.ManifestLastWriteUtc);
                Stream manifestStream = await manifestEntry.OpenAsync(cancellationToken).ConfigureAwait(false);
                await using (manifestStream.ConfigureAwait(false))
                {
                    await manifestStream.WriteAsync(manifest, cancellationToken).ConfigureAwait(false);
                }
            }

            await FlushToDiskAsync(file, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Entries are looked up by the ordinal ZIP form of their name (segments joined with <c>/</c>) and the plan is checked against the archive and the
    /// destination before the destination is created, so a refused plan writes nothing. Progress
    /// reports the bytes written so far, across all entries.
    /// <para>
    /// The archive is opened with the shared-read rule of <see cref="OpenSharedReadAsync"/> and retried on the transient
    /// lock codes, so a sync client holding it does not fail an extraction that inspection already passed.
    /// Every entry is written only up to its planned <see cref="ExtractionEntry.Length"/>: a deflate bomb with lying
    /// sizes fails with <see cref="InvalidDataException"/> after at most one byte too many instead of filling the disk
    /// (T-05-07, RST-03). The bound lives in the extractor alone; the copy the backup packer shares stays unbounded.
    /// </para>
    /// <para>
    /// Each extracted file is flushed to disk before it is closed, so a staging folder verified before the move-aside still
    /// holds its data after a power loss (T-05-35). The cost is one flush per file. Folder entries are not flushed:
    /// .NET has no portable folder flush.
    /// </para>
    /// </remarks>
    public async Task ExtractArchiveAsync(string archivePath, string destinationDirectory, ExtractionPlan plan, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ValidatePlan(plan);
        if (Directory.Exists(destinationDirectory) || File.Exists(destinationDirectory))
        {
            throw new IOException($"The destination '{destinationDirectory}' already exists.");
        }

        string root = Path.GetFullPath(destinationDirectory);
        FileStream? file = null;
        await RetryOnLockAsync(() => file = OpenSharedReadStream(archivePath), IsTransientLock, cancellationToken).ConfigureAwait(false);
        await using (file!.ConfigureAwait(false))
        {
            ZipArchive archive = await ZipArchive.CreateAsync(file!, ZipArchiveMode.Read, leaveOpen: true, entryNameEncoding: ZipNameEncoding, cancellationToken).ConfigureAwait(false);
            await using (archive.ConfigureAwait(false))
            {
                // Names are compared in their ZIP form, so an entry written as "dir\\b.bin" is found by "dir/b.bin".
                // ZipArchive accepts duplicate names; a planned name that occurs twice, in either spelling, cannot be
                // told apart, so it fails closed.
                Dictionary<string, ZipArchiveEntry> byName = new(StringComparer.Ordinal);
                HashSet<string> ambiguous = new(StringComparer.Ordinal);
                foreach (ZipArchiveEntry candidate in archive.Entries)
                {
                    string key = candidate.FullName.Replace('\\', '/');
                    if (!byName.TryAdd(key, candidate))
                    {
                        ambiguous.Add(key);
                    }
                }

                List<(ExtractionEntry Planned, ZipArchiveEntry Source, string Target)> work = new(plan.Entries.Count);
                foreach (ExtractionEntry planned in plan.Entries)
                {
                    string name = planned.EntryPath.ZipName;
                    if (!byName.TryGetValue(name, out ZipArchiveEntry? source) || ambiguous.Contains(name))
                    {
                        throw new InvalidDataException($"The archive has no single entry named '{name}'.");
                    }

                    work.Add((planned, source, ResolveInside(root, planned.EntryPath)));
                }

                string[] directories = [.. plan.EmptyDirectories.Select(directory => ResolveInside(root, directory))];

                Directory.CreateDirectory(root);
                long written = 0;
                foreach ((ExtractionEntry planned, ZipArchiveEntry source, string target) in work)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    written += await ExtractOneAsync(source, target, planned.Length, written, progress, cancellationToken).ConfigureAwait(false);
                    File.SetLastWriteTimeUtc(target, planned.LastWriteUtc is { } stamp ? Settable(DateTime.SpecifyKind(stamp, DateTimeKind.Utc)) : EntryTimeUtc(source));
                }

                foreach (string directory in directories)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Directory.CreateDirectory(directory);
                }
            }
        }
    }

    /// <inheritdoc />
    public ValueTask<Stream> OpenSharedReadAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return new ValueTask<Stream>(OpenSharedReadStream(path));
    }

    // Windows takes the file time zero, 1601-01-01, as "leave the time alone", so such a file would keep the time of its extraction
    // and the restore would be refused. The next time it can hold is 100 ns later.
    internal static DateTime Settable(DateTime utc) => utc.Ticks == DateTime.FromFileTimeUtc(0).Ticks ? utc.AddTicks(1) : utc;

    // FileShare.ReadWrite | FileShare.Delete: a game may still hold the file open for writing, and
    // v1's FileShare.Read refused such a file. The rule lives here, in one file (CONT-08).
    private static FileStream OpenSharedReadStream(string path) =>
        new(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

    private static bool IsTransientLock(IOException exception) => TransientLockHResults.Contains(exception.HResult);

    // Only the low 16 bits decide, never the facility bits or the message (RST-12 precision).
    internal static bool IsTransientFolderMoveLock(IOException exception) => FolderMoveLockCodes.Contains(exception.HResult & 0xFFFF);

    private static Task FlushToDiskAsync(FileStream stream, CancellationToken cancellationToken) =>
        Task.Run(() => stream.Flush(flushToDisk: true), cancellationToken);

    /// <summary>
    /// Runs <paramref name="action"/> on the thread pool and tries again after <see cref="RetryDelay"/>
    /// on the injected clock when it fails with an <see cref="IOException"/> that <paramref name="isTransient"/>
    /// accepts, up to <see cref="MaxAttempts"/> times. Every other exception (an
    /// <see cref="UnauthorizedAccessException"/> included), and the last attempt's, propagates unchanged.
    /// </summary>
    private async Task RetryOnLockAsync(Action action, Func<IOException, bool> isTransient, CancellationToken cancellationToken)
    {
        for (int attempt = 1; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await Task.Run(action, cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (IOException ex) when (attempt < MaxAttempts && isTransient(ex))
            {
                await Task.Delay(RetryDelay, _timeProvider, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Deletes a folder tree without ever following a link: a real link is removed as the link it
    /// is, so a junction inside the tree cannot make the delete reach the user's other data (T-02-26, T-05-08).
    /// Never <c>Directory.Delete(path, recursive: true)</c>, which would walk through such a link on Windows.
    /// </summary>
    /// <remarks>
    /// IN-04: the reparse flag alone does not make an item a link. A OneDrive Files On-Demand placeholder folder
    /// carries it too but is real save content, so <see cref="ReparseRules.IsDirectoryLink"/> and
    /// <see cref="ReparseRules.IsFileLink"/> decide; a reparse-flagged folder that is not a link is walked
    /// as content and a reparse-flagged file that is not a link is deleted as a file. No automated test can create a
    /// cloud placeholder folder, so that case is a manual UAT item (05-VALIDATION.md).
    /// <para>
    /// A volume mount point is an <c>IO_REPARSE_TAG_MOUNT_POINT</c> reparse point like a junction, and
    /// <c>Directory.ResolveLinkTarget</c> returns its target, so <see cref="ReparseRules.IsDirectoryLink"/> is true:
    /// it is removed with the non-recursive <c>Directory.Delete</c> and the mounted volume is never entered. If Windows
    /// refuses to remove a mount point that way, the delete throws and the restore ends "Restored" with the trash folder
    /// as a reported leftover, which keeps data (T-05-36). No automated test mounts a volume (it needs elevation); a
    /// manual UAT row covers it.
    /// </para>
    /// A missing path is already deleted, and a tree half-deleted by an earlier failed call is finished by the next call.
    /// </remarks>
    internal static void DeleteTree(string root)
    {
        EnumerationOptions everything = new() { AttributesToSkip = 0, IgnoreInaccessible = false };

        // A stack of its own, not recursion: an archive can hold thousands of nested folders, and a stack overflow ends the
        // process, also in the recovery that would have to delete the same folder (BHV-RESTORE-164).
        Stack<(string Path, bool Emptied)> pending = new();
        pending.Push((root, false));
        while (pending.TryPop(out (string Path, bool Emptied) next))
        {
            string path = next.Path;
            if (next.Emptied)
            {
                Directory.Delete(path, recursive: false);
                continue;
            }

            FileAttributes attributes;
            try
            {
                attributes = File.GetAttributes(path);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                continue;
            }

            if (IsLink(path, attributes))
            {
                DeleteLink(path, attributes);
                continue;
            }

            if (!attributes.HasFlag(FileAttributes.Directory))
            {
                throw new IOException($"'{path}' is a file, not a folder.");
            }

            // Before the children go, not after: on POSIX a folder without its write bit refuses to unlink them. Windows ignores
            // a folder's read-only attribute for its children, so this order is harmless there.
            if (attributes.HasFlag(FileAttributes.ReadOnly))
            {
                File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
            }

            pending.Push((path, true));
            foreach (FileSystemInfo entry in new DirectoryInfo(path).EnumerateFileSystemInfos("*", everything).ToList())
            {
                FileAttributes entryAttributes = entry.Attributes;
                if (IsLink(entry.FullName, entryAttributes))
                {
                    DeleteLink(entry.FullName, entryAttributes);
                }
                else if (entryAttributes.HasFlag(FileAttributes.Directory))
                {
                    pending.Push((entry.FullName, false));
                }
                else
                {
                    if (entryAttributes.HasFlag(FileAttributes.ReadOnly))
                    {
                        File.SetAttributes(entry.FullName, entryAttributes & ~FileAttributes.ReadOnly);
                    }

                    File.Delete(entry.FullName);
                }
            }
        }
    }

    // The reparse flag is necessary, not sufficient: a cloud placeholder carries it without being a link (IN-04).
    private static bool IsLink(string path, FileAttributes attributes) =>
        attributes.HasFlag(FileAttributes.Directory)
            ? ReparseRules.IsDirectoryLink(path, attributes)
            : ReparseRules.IsFileLink(path, attributes);

    // A directory link needs RemoveDirectory on Windows; on Unix every link, to a file or a folder, is unlinked.
    private static void DeleteLink(string path, FileAttributes attributes)
    {
        if (OperatingSystem.IsWindows() && attributes.HasFlag(FileAttributes.Directory))
        {
            Directory.Delete(path, recursive: false);
        }
        else
        {
            File.Delete(path);
        }
    }

    private static void ValidatePayload(ArchivePayload payload)
    {
        HashSet<string> seen = new(WindowsPathComparer.Instance);
        foreach (ArchiveEntryPath entry in payload.Entries.Select(e => e.EntryPath))
        {
            RequireOutsideManifestArea(entry);
            if (entry.IsDirectory)
            {
                throw new ArgumentException($"The payload file entry '{entry.Value}' names a directory.", nameof(payload));
            }

            RequireUnique(seen, entry);
        }

        foreach (ArchiveEntryPath directory in payload.EmptyDirectories)
        {
            RequireOutsideManifestArea(directory);
            RequireUnique(seen, directory);
        }

        static void RequireUnique(HashSet<string> seen, ArchiveEntryPath path)
        {
            if (!seen.Add(string.Join('/', path.Segments)))
            {
                throw new ArgumentException($"The entry '{path.Value}' occurs twice under the Windows name comparison.", nameof(payload));
            }
        }
    }

    private static void ValidatePlan(ExtractionPlan plan)
    {
        HashSet<string> seen = new(WindowsPathComparer.Instance);
        foreach (ArchiveEntryPath entry in plan.Entries.Select(e => e.EntryPath))
        {
            RequireOutsideManifestArea(entry);
            if (entry.IsDirectory)
            {
                throw new ArgumentException($"The planned file entry '{entry.Value}' names a directory.", nameof(plan));
            }

            if (!seen.Add(string.Join('/', entry.Segments)))
            {
                throw new ArgumentException($"The entry '{entry.Value}' occurs twice under the Windows name comparison.", nameof(plan));
            }
        }

        foreach (ExtractionEntry planned in plan.Entries)
        {
            if (planned.Length < 0)
            {
                throw new ArgumentException($"The planned length of '{planned.EntryPath.Value}' is negative.", nameof(plan));
            }
        }

        foreach (ArchiveEntryPath directory in plan.EmptyDirectories)
        {
            RequireOutsideManifestArea(directory);
        }
    }

    // The manifest area is written by CreateArchive and never extracted: it describes the archive, it is not save data.
    private static void RequireOutsideManifestArea(ArchiveEntryPath entry)
    {
        if (WindowsPathComparer.Instance.Equals(entry.Segments[0], ".savegamebunker"))
        {
            throw new ArgumentException($"The entry '{entry.Value}' lies in the reserved '.savegamebunker/' area.");
        }
    }

    // A target must lie strictly inside the destination; a validated entry cannot leave it, so this is the second line of defence.
    private static string ResolveInside(string root, ArchiveEntryPath entry)
    {
        string target = Path.GetFullPath(Path.Combine([root, .. entry.Segments]));
        if (WindowsPathComparer.Instance.Equals(target, root) || !WindowsPathComparer.IsSameOrInside(target, root))
        {
            throw new InvalidDataException($"The entry '{entry.Value}' resolves outside the destination folder.");
        }

        return target;
    }

    // An EmptyDirectories item is a folder whether or not its name ends in a separator: Snapshot holds empty
    // folders as plain names, and without the trailing '/' the archive would record a zero-byte file.
    private static string DirectoryZipName(ArchiveEntryPath directory) =>
        directory.IsDirectory ? directory.ZipName : directory.ZipName + "/";

    private static DateTimeOffset ToZipTime(DateTime utc)
    {
        // The DOS time carries the wall-clock digits of the local time, which is what Explorer shows.
        DateTime local = DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
        DateTime clamped = local < ZipMinimum ? ZipMinimum : local > ZipMaximum ? ZipMaximum : local;
        return new DateTimeOffset(DateTime.SpecifyKind(clamped, DateTimeKind.Unspecified), TimeSpan.Zero);
    }

    // Exactly one of the two results is set. Only the open of the source is guarded: it happens before CreateEntry, so
    // a refused file leaves no half entry behind, while a failure after the entry exists still fails the call (RESEARCH F2);
    // a failed read of the source says so.
    private async Task<(PackedEntry? Packed, SkippedEntry? Skipped)> PackAsync(ZipArchive archive, ArchivePayloadEntry entry, long alreadyPacked, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        Stream source;
        try
        {
            source = await OpenSharedReadAsync(entry.SourcePath, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (null, new SkippedEntry(entry.EntryPath, UnreadableClassifier.Classify(ex)));
        }

        await using (source.ConfigureAwait(false))
        {
            ZipArchiveEntry zipEntry = archive.CreateEntry(entry.EntryPath.ZipName, CompressionLevel.Optimal);
            zipEntry.LastWriteTime = ToZipTime(entry.LastWriteUtc);

            using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long length;
            Stream target = await zipEntry.OpenAsync(cancellationToken).ConfigureAwait(false);
            await using (target.ConfigureAwait(false))
            {
                length = await CopyAsync(source, target, hash, alreadyPacked, progress, cancellationToken, cause => new SourceReadException(entry.EntryPath, cause)).ConfigureAwait(false);
            }

            return (new PackedEntry(entry.EntryPath, length, Convert.ToHexStringLower(hash.GetHashAndReset())), null);
        }
    }

    // The wall-clock digits of an entry's DOS time, unconverted, so they compare with the digits in an archive's name and
    // with another entry's (D-04). Core cannot read an entry time: only this file may.
    internal static DateTime EntryWallClock(ZipArchiveEntry source) => source.LastWriteTime.DateTime;

    // The entry's own time, for a plan that carries none (a legacy archive): DOS time, 2-second floor, the wall-clock
    // digits of the local time that CreateArchive wrote through ToZipTime. Core cannot read it: only this file may.
    private static DateTime EntryTimeUtc(ZipArchiveEntry source) =>
        DateTime.SpecifyKind(source.LastWriteTime.DateTime, DateTimeKind.Local).ToUniversalTime();

    // Copies at most expectedLength + 1 bytes and fails unless exactly expectedLength arrived, so an entry whose declared
    // size lies cannot write to the end of the disk (T-05-07). The bound is local to the extractor: CopyAsync, which the
    // backup packer and CopyNewAsync share, stays unbounded.
    private static async Task<long> ExtractOneAsync(ZipArchiveEntry source, string target, long expectedLength, long alreadyWritten, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        Stream input = await source.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using (input.ConfigureAwait(false))
        {
            FileStream output = new(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous);
            await using (output.ConfigureAwait(false))
            {
                byte[] buffer = new byte[BufferSize];
                long copied = 0;
                int read;
                while (copied <= expectedLength
                    && (read = await input.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, expectedLength + 1 - copied)), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    copied += read;
                    progress?.Report(alreadyWritten + copied);
                }

                if (copied != expectedLength)
                {
                    throw new InvalidDataException($"The entry '{source.FullName}' holds {(copied > expectedLength ? "more" : "fewer")} bytes than the {expectedLength} it is expected to hold.");
                }

                await FlushToDiskAsync(output, cancellationToken).ConfigureAwait(false);
                return copied;
            }
        }
    }

    private static async Task<long> CopyAsync(Stream source, Stream target, IncrementalHash? hash, long alreadyCopied, IProgress<long>? progress, CancellationToken cancellationToken, Func<Exception, IOException>? readFailure = null)
    {
        byte[] buffer = new byte[BufferSize];
        long copied = 0;
        while (true)
        {
            int read;
            try
            {
                read = await source.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (readFailure is not null && ex is (IOException or UnauthorizedAccessException))
            {
                throw readFailure(ex);
            }

            if (read == 0)
            {
                break;
            }

            hash?.AppendData(buffer, 0, read);
            await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            copied += read;
            progress?.Report(alreadyCopied + copied);
        }

        return copied;
    }
}
