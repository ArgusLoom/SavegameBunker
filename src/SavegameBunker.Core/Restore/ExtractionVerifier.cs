using System.IO.Compression;
using System.Text;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Restore;

/// <summary>
/// Checks an extracted staging tree against the archive's manifest before anything is moved (RST-03, T-05-11).
/// </summary>
/// <remarks>
/// Independent of the extractor: it walks the staging folder and reads every file back through the shared-read seam, so
/// it never trusts what the extractor believes it wrote (the wiki's "verification must be independent" pitfall). A
/// difference in a path, a length or a SHA-256, or an empty folder that is missing or extra, fails the check. Content
/// decides; the last-write time only guards against a wrong file of equal content, so it may differ by up to
/// <see cref="TimeTolerance"/>. Plan 05-09 calls it read-only for the FinishRestore re-check of a staging folder.
/// </remarks>
internal sealed class ExtractionVerifier(SaveFolders saveFolders, Hasher hasher, IFileOperations files, TimeProvider clock)
{
    /// <summary>
    /// The largest last-write difference that still passes: the 2 s granularity of FAT and exFAT, so a save volume with
    /// coarse timestamps does not refuse every archive an NTFS volume made. Content decides, time only guards.
    /// </summary>
    internal static readonly TimeSpan TimeTolerance = TimeSpan.FromSeconds(2);

    private readonly SaveFolders _saveFolders = saveFolders;
    private readonly Hasher _hasher = hasher;
    private readonly IFileOperations _files = files;
    private readonly TimeProvider _clock = clock;

    // Explicit, because an entry without the UTF-8 flag is otherwise read in the machine's code page (RESEARCH F10).
    private static readonly UTF8Encoding EntryNames = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Compares <paramref name="stagingRoot"/> with <paramref name="manifest"/>. Success is <c>true</c>; a failure is
    /// <see cref="ErrorCode.VerificationFailed"/> naming the staging folder, with the first differing path in its detail.
    /// </summary>
    /// <param name="stagingRoot">The extracted folder.</param>
    /// <param name="manifest">What the archive claims to hold.</param>
    /// <param name="ct">Cancels the walk and the hashing.</param>
    public async Task<Result<bool>> VerifyAsync(string stagingRoot, Manifest manifest, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(stagingRoot);
        ArgumentNullException.ThrowIfNull(manifest);

        WalkResult walk = await _saveFolders.WalkAsync(stagingRoot, ct).ConfigureAwait(false);
        Snapshot walked = walk.Snapshot;
        if (walked.Presence == Presence.Missing)
        {
            return Fail(stagingRoot, ".", "the staging folder does not exist");
        }

        if (walked.Unreadable.Count > 0)
        {
            return Fail(stagingRoot, walked.Unreadable[0].RelativePath, "it could not be read");
        }

        Snapshot baseline = manifest.ToSnapshot(stagingRoot);
        DiffResult shape = Diff.Compare(baseline, walked, new DiffOptions(DiffLevel.Metadata, TimeSpan.MaxValue));
        if (!shape.IsEqual)
        {
            return Fail(stagingRoot, FirstPath(shape), "its path or length differs from the manifest");
        }

        HashResult hashed = await _hasher.FillAsync(walked, null, null, ct).ConfigureAwait(false);
        if (hashed.Filled is null)
        {
            return Fail(stagingRoot, hashed.Unreadable[0].RelativePath, "it could not be read back");
        }

        DiffResult content = Diff.Compare(baseline, hashed.Filled, DiffOptions.ContentExact);
        if (!content.IsEqual)
        {
            return Fail(stagingRoot, FirstPath(content), "its SHA-256 differs from the manifest");
        }

        Dictionary<string, DateTime> expected = manifest.Files.ToDictionary(
            file => file.Path,
            file => file.LastWriteUtc,
            WindowsPathComparer.Instance);
        foreach (FileEntry file in hashed.Filled.Files)
        {
            TimeSpan difference = (file.LastWriteUtc - expected[file.RelativePath]).Duration();
            if (difference > TimeTolerance)
            {
                return Fail(stagingRoot, file.RelativePath, "its last write time differs from the manifest by more than 2 s");
            }
        }

        return Result.Ok(true);
    }

    /// <summary>
    /// Compares <paramref name="stagingRoot"/> with the central directory of the legacy archive at
    /// <paramref name="archivePath"/>, which has no manifest: the same files and folders, and for each file the length and
    /// CRC-32 the central directory records. Success is <c>true</c>; a failure is <see cref="ErrorCode.VerificationFailed"/>
    /// naming the staging folder, with the first differing entry in ZIP form in its detail.
    /// </summary>
    /// <remarks>
    /// The extracted file is hashed, not the entry stream: .NET 10 does not check an entry's CRC while it reads the entry
    /// (measured on 10.0.16: a stored entry with one flipped byte reads without error), so a hash of the entry stream
    /// compared with the file written from that same stream would always agree and never catch a damaged byte. The CRC-32
    /// and length of the extracted file against the values in the central directory can (<see cref="Crc32"/>). No entry
    /// stream is opened here, only the central directory is read. A legacy entry's time is the ZIP's own and is not checked.
    /// </remarks>
    /// <param name="stagingRoot">The extracted folder.</param>
    /// <param name="archivePath">The legacy archive the folder was extracted from.</param>
    /// <param name="ct">Cancels the walk and the hashing.</param>
    public async Task<Result<bool>> VerifyLegacyAsync(string stagingRoot, string archivePath, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(stagingRoot);
        ArgumentNullException.ThrowIfNull(archivePath);

        WalkResult walk = await _saveFolders.WalkAsync(stagingRoot, ct).ConfigureAwait(false);
        Snapshot walked = walk.Snapshot;
        if (walked.Presence == Presence.Missing)
        {
            return Fail(stagingRoot, ".", "the staging folder does not exist");
        }

        if (walked.Unreadable.Count > 0)
        {
            return Fail(stagingRoot, walked.Unreadable[0].RelativePath, "it could not be read");
        }

        Result<Stream> opened = await ArchiveOpener.OpenAsync(_files, _clock, archivePath, ct).ConfigureAwait(false);
        if (!opened.IsSuccess)
        {
            return Fail(stagingRoot, ".", $"the archive could not be read again ({opened.Error!.Code})");
        }

        try
        {
            Stream stream = opened.Value!;
            await using (stream.ConfigureAwait(false))
            {
                ZipArchive zip = await ZipArchive.CreateAsync(stream, ZipArchiveMode.Read, leaveOpen: false, EntryNames, ct).ConfigureAwait(false);
                await using (zip.ConfigureAwait(false))
                {
                    return await CompareLegacyAsync(zip, walked, stagingRoot, ct).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex) when (ArchiveOpener.IsDamagedZip(ex))
        {
            return Fail(stagingRoot, ".", $"the archive could not be read again ({ex.Message})");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Fail(stagingRoot, ".", $"the archive could not be read again ({ex.Message})");
        }
    }

    private async Task<Result<bool>> CompareLegacyAsync(ZipArchive zip, Snapshot walked, string stagingRoot, CancellationToken ct)
    {
        Dictionary<string, ZipArchiveEntry> expected = new(WindowsPathComparer.Instance);
        HashSet<string> folders = new(WindowsPathComparer.Instance);
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            if (RestoreArchiveInspector.IsInReservedArea(entry.FullName))
            {
                continue;
            }

            Result<ArchiveEntryPath> name = ArchiveEntryPath.Validate(entry.FullName);
            if (!name.IsSuccess)
            {
                return Fail(stagingRoot, entry.FullName, "its name is refused");
            }

            string key = string.Join('/', name.Value!.Segments);
            if (name.Value.IsDirectory)
            {
                folders.Add(key);
            }
            else if (!expected.TryAdd(key, entry))
            {
                return Fail(stagingRoot, key, "two entries share its name");
            }
        }

        Dictionary<string, FileEntry> extracted = walked.Files.ToDictionary(file => file.RelativePath, WindowsPathComparer.Instance);
        foreach (string key in expected.Keys)
        {
            if (!extracted.ContainsKey(key))
            {
                return Fail(stagingRoot, key, "it is missing from the extracted folder");
            }
        }

        foreach (string path in extracted.Keys)
        {
            if (!expected.ContainsKey(path))
            {
                return Fail(stagingRoot, path, "it is not in the archive");
            }
        }

        // A folder of the archive exists when a file or an empty folder lies below it, or it is an empty folder itself.
        HashSet<string> present = new(walked.EmptyDirectories, WindowsPathComparer.Instance);
        foreach (string path in extracted.Keys.Concat(walked.EmptyDirectories))
        {
            for (int cut = path.IndexOf('/', StringComparison.Ordinal); cut >= 0; cut = path.IndexOf('/', cut + 1))
            {
                present.Add(path[..cut]);
            }
        }

        foreach (string folder in folders)
        {
            if (!present.Contains(folder))
            {
                return Fail(stagingRoot, folder + "/", "the folder is missing from the extracted folder");
            }
        }

        foreach (string empty in walked.EmptyDirectories)
        {
            if (!folders.Contains(empty))
            {
                return Fail(stagingRoot, empty + "/", "the folder is not in the archive");
            }
        }

        foreach ((string key, ZipArchiveEntry entry) in expected)
        {
            string file = Path.Combine(walked.Root, extracted[key].RelativePath.Replace('/', Path.DirectorySeparatorChar));
            (long length, uint crc) result;
            try
            {
                Stream stream = await _files.OpenSharedReadAsync(file, ct).ConfigureAwait(false);
                await using (stream.ConfigureAwait(false))
                {
                    result = await Crc32.ComputeAsync(stream, ct).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return Fail(stagingRoot, key, "it could not be read back");
            }

            if (result.length != entry.Length)
            {
                return Fail(stagingRoot, key, "its length differs from the central directory");
            }

            if (result.crc != entry.Crc32)
            {
                return Fail(stagingRoot, key, "its CRC-32 differs from the central directory");
            }
        }

        return Result.Ok(true);
    }

    private static string FirstPath(DiffResult diff) =>
        diff.Added.Concat(diff.Removed).Concat(diff.Modified.Select(modified => modified.RelativePath)).First();

    private static Result<bool> Fail(string stagingRoot, string relativePath, string reason) =>
        Result.Fail<bool>(OperationError.Of(ErrorCode.VerificationFailed, stagingRoot).WithDetail($"{relativePath}: {reason}"));
}
