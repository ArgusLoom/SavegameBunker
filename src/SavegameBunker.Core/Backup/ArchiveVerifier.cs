using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Backup;

/// <summary>What <see cref="ArchiveVerifier.VerifyAsync"/> accepted.</summary>
/// <param name="Manifest">The manifest of a v2 archive; null for a legacy archive, which has none.</param>
/// <param name="Entries">The number of file entries read to the end (directory entries and the manifest not counted).</param>
/// <param name="PayloadBytes">The number of uncompressed bytes read across them.</param>
internal sealed record VerifiedArchive(Manifest? Manifest, int Entries, long PayloadBytes);

/// <summary>
/// Reads an archive back and decides whether it can be trusted (BAK-04). A v2 archive must hold exactly the
/// files and empty folders its manifest lists, each with the manifest's length and SHA-256; a legacy archive,
/// which has no hashes, must read to the end with every entry as long as it declares (v1's rule).
/// </summary>
/// <remarks>
/// Every payload entry is read to the end through the async entry API. The ZIP CRC is not relied on: .NET
/// does not check it while reading, so the hash is what catches a flipped byte (SPEC). The manifest is parsed
/// fail-closed before any payload entry is read (C1). Every name is checked with <see cref="ArchiveEntryPath"/>
/// and compared under <see cref="WindowsPathComparer"/> (case-insensitive, no normalization folding, as NTFS
/// names files), so an archive cannot carry an extra, duplicate or case-colliding entry past verification (T-04-14). The read of each entry is bounded by the length the manifest
/// (or the header of a legacy entry) declares, so a hostile stream cannot stall the verifier (T-04-16).
/// Entry names are decoded as UTF-8, never through the machine's code page (RESEARCH F10).
/// <para>
/// A damaged archive is a failed result, never an exception: <see cref="ErrorCode.ArchiveCorrupt"/> with the
/// reason in <see cref="OperationError.Detail"/>, <see cref="ErrorCode.ArchiveManifestInvalid"/> for a broken
/// manifest, and the code of <see cref="ArchiveOpener"/> when the file cannot be opened. Only a cancellation
/// throws; the stream is closed first.
/// </para>
/// </remarks>
internal sealed class ArchiveVerifier(IFileOperations files, TimeProvider clock)
{
    private const int BufferSize = 81920;

    // Explicit, because an entry without the UTF-8 flag is otherwise read in the machine's code page (RESEARCH F10).
    private static readonly UTF8Encoding EntryNames = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Verifies the archive at <paramref name="archivePath"/>.</summary>
    /// <param name="archivePath">The archive, opened through the bounded retry on a sharing violation.</param>
    /// <param name="bytes">Receives the cumulative number of payload bytes read.</param>
    /// <param name="ct">Cancels the verification between two buffers.</param>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public async Task<Result<VerifiedArchive>> VerifyAsync(string archivePath, IProgress<long>? bytes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(archivePath);
        try
        {
            Result<Stream> opened = await ArchiveOpener.OpenAsync(files, clock, archivePath, ct).ConfigureAwait(false);
            if (!opened.IsSuccess)
            {
                return Result.Fail<VerifiedArchive>(opened.Error!);
            }

            Stream stream = opened.Value!;
            await using (stream.ConfigureAwait(false))
            {
                ZipArchive zip = await ZipArchive.CreateAsync(stream, ZipArchiveMode.Read, leaveOpen: false, EntryNames, ct).ConfigureAwait(false);
                await using (zip.ConfigureAwait(false))
                {
                    return await VerifyEntriesAsync(zip, archivePath, bytes, ct).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex) when (ArchiveOpener.IsDamagedZip(ex))
        {
            // Not a ZIP, a truncated one, a broken deflate stream or a method this build cannot read.
            return Corrupt(archivePath, ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Result.Fail<VerifiedArchive>(ArchiveOpener.ToError(archivePath, ex));
        }
    }

    private static async Task<Result<VerifiedArchive>> VerifyEntriesAsync(ZipArchive zip, string path, IProgress<long>? bytes, CancellationToken ct)
    {
        Result<Manifest?> read = await ArchiveStore.ReadManifestEntryAsync(zip, path, ct).ConfigureAwait(false);
        if (!read.IsSuccess)
        {
            return Result.Fail<VerifiedArchive>(read.Error!);
        }

        Manifest? manifest = read.Value;
        List<(ZipArchiveEntry Entry, string Key)> fileEntries = [];
        List<string> directoryKeys = [];
        HashSet<string> seen = new(WindowsPathComparer.Instance);
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            Result<ArchiveEntryPath> name = ArchiveEntryPath.Validate(entry.FullName);
            if (!name.IsSuccess)
            {
                return Corrupt(path, $"An entry name is refused ({name.Error!.Code}): '{entry.FullName}'.");
            }

            string key = string.Join('/', name.Value!.Segments);
            if (!seen.Add(key))
            {
                return Corrupt(path, $"Two entries share the name '{key}' under the Windows name comparison.");
            }

            if (name.Value.IsDirectory)
            {
                directoryKeys.Add(key);
            }
            else if (manifest is null || !WindowsPathComparer.Instance.Equals(key, ArchivePayload.ManifestEntryName))
            {
                fileEntries.Add((entry, key));
            }
        }

        Dictionary<string, ManifestFile>? expected = null;
        if (manifest is not null)
        {
            expected = manifest.Files.ToDictionary(f => f.Path, WindowsPathComparer.Instance);
            Result<VerifiedArchive>? membership = CheckMembership(path, manifest, expected, fileEntries, directoryKeys);
            if (membership is not null)
            {
                return membership;
            }
        }

        long total = 0;
        foreach ((ZipArchiveEntry entry, string key) in fileEntries)
        {
            ManifestFile? wanted = expected?[key];
            long limit = wanted?.Length ?? entry.Length;
            (long length, string? hash, bool overlong) = await ReadToEndAsync(entry, limit, wanted is not null, total, bytes, ct).ConfigureAwait(false);
            total += length;

            if (overlong || length != limit)
            {
                return Corrupt(path, $"The entry '{key}' holds {(overlong ? "more" : "fewer")} bytes than the {(wanted is null ? "entry header" : "manifest")} declares.");
            }

            if (wanted is not null && !string.Equals(hash, wanted.Sha256, StringComparison.Ordinal))
            {
                return Corrupt(path, $"The entry '{key}' does not match the SHA-256 in the manifest.");
            }
        }

        return Result.Ok(new VerifiedArchive(manifest, fileEntries.Count, total));
    }

    // Exact membership both ways: what the archive holds is what the manifest lists, no more and no less,
    // and spelled the way the manifest spells it.
    internal static Result<VerifiedArchive>? CheckMembership(
        string path,
        Manifest manifest,
        Dictionary<string, ManifestFile> expected,
        List<(ZipArchiveEntry Entry, string Key)> fileEntries,
        List<string> directoryKeys)
    {
        foreach ((ZipArchiveEntry entry, string key) in fileEntries)
        {
            if (!expected.TryGetValue(key, out ManifestFile? listed))
            {
                return Corrupt(path, $"The archive holds '{key}', which the manifest does not list.");
            }

            // The extractor finds an entry by the exact manifest spelling, so a name that matches only under the
            // case-insensitive comparison would verify here and then fail to extract.
            if (!string.Equals(entry.FullName.Replace('\\', '/'), listed.Path, StringComparison.Ordinal))
            {
                return Corrupt(path, $"The entry '{entry.FullName}' is spelled differently from '{listed.Path}' in the manifest.");
            }
        }

        if (fileEntries.Count != expected.Count)
        {
            return Corrupt(path, "The manifest lists a file the archive does not hold.");
        }

        HashSet<string> listedDirectories = new(manifest.EmptyDirectories, WindowsPathComparer.Instance);
        foreach (string key in directoryKeys)
        {
            if (!listedDirectories.Contains(key))
            {
                return Corrupt(path, $"The archive holds the folder '{key}', which the manifest does not list.");
            }
        }

        return directoryKeys.Count != listedDirectories.Count
            ? Corrupt(path, "The manifest lists an empty folder the archive does not hold.")
            : null;
    }

    // Reads at most limit + 1 bytes, so an entry cannot run past what is declared for it.
    private static async Task<(long Length, string? Hash, bool Overlong)> ReadToEndAsync(
        ZipArchiveEntry entry,
        long limit,
        bool hashed,
        long alreadyRead,
        IProgress<long>? progress,
        CancellationToken ct)
    {
        Stream stream = await entry.OpenAsync(ct).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            using IncrementalHash? hash = hashed ? IncrementalHash.CreateHash(HashAlgorithmName.SHA256) : null;
            byte[] buffer = new byte[BufferSize];
            long length = 0;
            int read;
            while ((read = await stream.ReadAsync(buffer.AsMemory(), ct).ConfigureAwait(false)) > 0)
            {
                length += read;
                if (length > limit)
                {
                    return (length, null, true);
                }

                hash?.AppendData(buffer, 0, read);
                progress?.Report(alreadyRead + length);
            }

            return (length, hash is null ? null : Convert.ToHexStringLower(hash.GetHashAndReset()), false);
        }
    }

    private static Result<VerifiedArchive> Corrupt(string path, string reason) =>
        Result.Fail<VerifiedArchive>(OperationError.Of(ErrorCode.ArchiveCorrupt, path).WithDetail(reason));
}
