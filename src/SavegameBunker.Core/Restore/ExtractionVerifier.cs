using SavegameBunker.Core.Backup;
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
internal sealed class ExtractionVerifier(SaveFolders saveFolders, Hasher hasher)
{
    /// <summary>
    /// The largest last-write difference that still passes: the 2 s granularity of FAT and exFAT, so a save volume with
    /// coarse timestamps does not refuse every archive an NTFS volume made. Content decides, time only guards.
    /// </summary>
    internal static readonly TimeSpan TimeTolerance = TimeSpan.FromSeconds(2);

    private readonly SaveFolders _saveFolders = saveFolders;
    private readonly Hasher _hasher = hasher;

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

    private static string FirstPath(DiffResult diff) =>
        diff.Added.Concat(diff.Removed).Concat(diff.Modified.Select(modified => modified.RelativePath)).First();

    private static Result<bool> Fail(string stagingRoot, string relativePath, string reason) =>
        Result.Fail<bool>(OperationError.Of(ErrorCode.VerificationFailed, stagingRoot).WithDetail($"{relativePath}: {reason}"));
}
