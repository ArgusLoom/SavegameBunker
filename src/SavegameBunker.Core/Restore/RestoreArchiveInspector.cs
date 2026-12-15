using System.IO.Compression;
using System.Text;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Restore;

/// <summary>What <see cref="RestoreArchiveInspector"/> decided about an archive.</summary>
internal enum InspectionVerdict
{
    /// <summary>The archive can be extracted as it stands; <see cref="ArchiveInspection.Plan"/> says how.</summary>
    Usable,

    /// <summary>The archive is definitively not restorable (missing, damaged, hostile, over a limit, another game's); the question is not asked.</summary>
    Refused,

    /// <summary>The archive could not be read now (access denied, a sharing lock, an offline cloud file); the question is still asked and the inspection runs again before the journal.</summary>
    Inconclusive,
}

/// <summary>The result of one inspection.</summary>
/// <param name="Verdict">Whether the archive is usable, refused, or could not be judged now.</param>
/// <param name="Manifest">The manifest of a v2 archive; <c>null</c> for a legacy archive and for any verdict but <see cref="InspectionVerdict.Usable"/>.</param>
/// <param name="Plan">What to extract; <c>null</c> unless <see cref="InspectionVerdict.Usable"/>.</param>
/// <param name="Error">Why the archive was refused or could not be judged; <c>null</c> when usable.</param>
internal sealed record ArchiveInspection(InspectionVerdict Verdict, Manifest? Manifest, ExtractionPlan? Plan, OperationError? Error)
{
    internal static ArchiveInspection Refused(OperationError error) => new(InspectionVerdict.Refused, null, null, error);

    internal static ArchiveInspection Inconclusive(OperationError error) => new(InspectionVerdict.Inconclusive, null, null, error);

    internal static ArchiveInspection Usable(Manifest? manifest, ExtractionPlan plan) => new(InspectionVerdict.Usable, manifest, plan, null);
}

/// <summary>
/// The structural check of an archive before the restore asks the user anything (RST-03, research D11). The archive is
/// untrusted input: a v1 archive, a hand-renamed file or a crafted ZIP all reach the same engine, so everything that
/// cannot be extracted as it stands is refused here, with nothing written.
/// </summary>
/// <remarks>
/// It reads the central directory and the manifest entry and never decompresses a payload entry. A refusal is definitive
/// (not found, not a ZIP, truncated, hostile, over a limit, another game's) and stops before the question. A failure to
/// read the file (access denied, a sharing lock, an offline cloud file) is only <see cref="InspectionVerdict.Inconclusive"/>:
/// the question is still asked, as v1 did, and the inspection runs again after the safety copy (research Pitfall 1).
/// </remarks>
internal sealed class RestoreArchiveInspector(IFileOperations files, TimeProvider clock)
{
    // Explicit, because an entry without the UTF-8 flag is otherwise read in the machine's code page (RESEARCH F10).
    private static readonly UTF8Encoding EntryNames = new(encoderShouldEmitUTF8Identifier: false);

    private readonly IFileOperations _files = files;
    private readonly TimeProvider _clock = clock;

    /// <summary>
    /// Inspects the archive at <paramref name="archivePath"/> for <paramref name="game"/>. Never throws for a file
    /// problem; only a cancellation throws.
    /// </summary>
    /// <param name="archivePath">The archive, opened through the bounded retry on a sharing violation.</param>
    /// <param name="game">The game being restored; a v2 archive of another game is refused (RST-03).</param>
    /// <param name="ct">Cancels the inspection.</param>
    public async Task<ArchiveInspection> InspectAsync(string archivePath, GameId game, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(archivePath);
        ArgumentNullException.ThrowIfNull(game);
        try
        {
            Result<Stream> opened = await ArchiveOpener.OpenAsync(_files, _clock, archivePath, ct).ConfigureAwait(false);
            if (!opened.IsSuccess)
            {
                return FromReadError(opened.Error!);
            }

            Stream stream = opened.Value!;
            await using (stream.ConfigureAwait(false))
            {
                ZipArchive zip = await ZipArchive.CreateAsync(stream, ZipArchiveMode.Read, leaveOpen: false, EntryNames, ct).ConfigureAwait(false);
                await using (zip.ConfigureAwait(false))
                {
                    return await InspectEntriesAsync(zip, archivePath, game, ct).ConfigureAwait(false);
                }
            }
        }
        catch (Exception ex) when (ArchiveOpener.IsDamagedZip(ex))
        {
            // First: EndOfStreamException is an IOException, and a damaged archive is not a read failure.
            return ArchiveInspection.Refused(Corrupt(archivePath, ex.Message));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return FromReadError(ArchiveOpener.ToError(archivePath, ex));
        }
    }

    /// <summary>
    /// Whether <paramref name="entryName"/> lies in the app's own <c>.savegamebunker</c> folder, with the trailing dots
    /// and spaces Windows strips from a name, the way <see cref="ArchiveStore"/> reads the reserved folder.
    /// </summary>
    internal static bool IsInReservedArea(string entryName)
    {
        int cut = entryName.IndexOfAny(['/', '\\']);
        string first = (cut < 0 ? entryName : entryName[..cut]).TrimEnd('.', ' ');
        return string.Equals(first, ".savegamebunker", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<ArchiveInspection> InspectEntriesAsync(ZipArchive zip, string path, GameId game, CancellationToken ct)
    {
        List<(ZipArchiveEntry Entry, string Key)> fileEntries = [];
        List<ArchiveEntryPath> folderNames = [];
        List<(ZipArchiveEntry Entry, ArchiveEntryPath Name)> legacyFiles = [];
        List<string> directoryKeys = [];
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            Result<ArchiveEntryPath> name = ArchiveEntryPath.Validate(entry.FullName);
            if (!name.IsSuccess)
            {
                return ArchiveInspection.Refused(name.Error!);
            }

            string key = string.Join('/', name.Value!.Segments);
            if (name.Value.IsDirectory)
            {
                directoryKeys.Add(key);
                if (!IsInReservedArea(entry.FullName))
                {
                    folderNames.Add(name.Value);
                }
            }
            else
            {
                fileEntries.Add((entry, key));
                if (!IsInReservedArea(entry.FullName))
                {
                    legacyFiles.Add((entry, name.Value));
                }
            }
        }

        Result<Manifest?> read = await ArchiveStore.ReadManifestEntryAsync(zip, path, ct).ConfigureAwait(false);
        if (!read.IsSuccess)
        {
            return ArchiveInspection.Refused(read.Error!);
        }

        if (read.Value is not { } manifest)
        {
            return ArchiveInspection.Usable(
                null,
                new ExtractionPlan(
                    [.. legacyFiles.Select(file => new ExtractionEntry(file.Name, null, file.Entry.Length))],
                    folderNames));
        }

        if (!string.Equals(manifest.GameId, game.Value, StringComparison.Ordinal))
        {
            return ArchiveInspection.Refused(OperationError.Of(ErrorCode.ArchiveGameMismatch, path));
        }

        if (manifest.Files.Select(file => file.Path).Concat(manifest.EmptyDirectories).Any(IsInReservedArea))
        {
            // The extractor refuses the reserved area with an exception; the question is not asked for such a manifest.
            return ArchiveInspection.Refused(
                OperationError.Of(ErrorCode.ArchiveManifestInvalid, path).WithDetail("An entry lies in the reserved area."));
        }

        Dictionary<string, ManifestFile> expected = manifest.Files.ToDictionary(file => file.Path, WindowsPathComparer.Instance);
        List<(ZipArchiveEntry Entry, string Key)> payload =
            [.. fileEntries.Where(file => !WindowsPathComparer.Instance.Equals(file.Key, ArchivePayload.ManifestEntryName))];
        Result<VerifiedArchive>? membership = ArchiveVerifier.CheckMembership(path, manifest, expected, payload, directoryKeys);
        if (membership is not null)
        {
            return ArchiveInspection.Refused(membership.Error!);
        }

        return PlanOf(manifest, path);
    }

    // The v2 plan follows the manifest's ordinal order; an entry name the manifest spells in a way the extractor refuses is a bad manifest.
    private static ArchiveInspection PlanOf(Manifest manifest, string path)
    {
        List<ExtractionEntry> entries = [];
        foreach (ManifestFile file in manifest.Files)
        {
            Result<ArchiveEntryPath> name = ArchiveEntryPath.Validate(file.Path);
            if (!name.IsSuccess)
            {
                return ArchiveInspection.Refused(OperationError.Of(ErrorCode.ArchiveManifestInvalid, path).WithDetail(file.Path));
            }

            entries.Add(new ExtractionEntry(name.Value!, file.LastWriteUtc, file.Length));
        }

        List<ArchiveEntryPath> directories = [];
        foreach (string directory in manifest.EmptyDirectories)
        {
            Result<ArchiveEntryPath> name = ArchiveEntryPath.Validate(directory + "/");
            if (!name.IsSuccess)
            {
                return ArchiveInspection.Refused(OperationError.Of(ErrorCode.ArchiveManifestInvalid, path).WithDetail(directory));
            }

            directories.Add(name.Value!);
        }

        return ArchiveInspection.Usable(manifest, new ExtractionPlan(entries, directories));
    }

    // A missing file is final; every other way of failing to read it may pass by the time the lock or the sync client lets go.
    private static ArchiveInspection FromReadError(OperationError error) =>
        error.Code == ErrorCode.ArchiveNotFound ? ArchiveInspection.Refused(error) : ArchiveInspection.Inconclusive(error);

    private static OperationError Corrupt(string path, string reason) =>
        OperationError.Of(ErrorCode.ArchiveCorrupt, path).WithDetail(reason);
}
