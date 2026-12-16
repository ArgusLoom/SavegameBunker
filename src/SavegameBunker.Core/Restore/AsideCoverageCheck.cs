using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Restore;

/// <summary>
/// Proves by content that an archive's manifest holds every file of a folder, which is the one condition under which
/// a restore may delete that folder (05-01 "Aside coverage", 05-04 step 17a, RST-09).
/// </summary>
/// <remarks>
/// Shared with startup recovery (05-09, input C). The order of the answers is deliberate: a file the manifest lacks
/// or holds with another length is known to be uncovered without reading anything, and a hash that differs is known
/// too, so both win over a file that could not be read; only when nothing uncovered was found does an unread file
/// make the answer <see cref="AsideCoverage.NotChecked"/>. A manifest file the folder lacks and an empty folder do not
/// count: deleting the folder cannot lose either. An entry the walk leaves out on purpose, a link included, makes the answer
/// <see cref="AsideCoverage.NotChecked"/>, because it was never compared. <c>Hasher.FillAsync</c> ignores a file that is missing from its
/// expected map, which is why the path and length test comes first and is not left to the hash step.
/// </remarks>
internal sealed class AsideCoverageCheck(SaveFolders saveFolders, Hasher hasher)
{
    private readonly SaveFolders _saveFolders = saveFolders;
    private readonly Hasher _hasher = hasher;

    /// <summary>Walks <paramref name="folder"/> and compares every file with <paramref name="manifest"/>.</summary>
    /// <param name="folder">The aside folder.</param>
    /// <param name="manifest">The manifest of the verified safety archive; an empty manifest asks "does the folder hold no file at all".</param>
    /// <param name="ct">Cancels the check; the engine passes <see cref="CancellationToken.None"/> after the swap began.</param>
    public async Task<AsideCoverage> CheckAsync(string folder, Manifest manifest, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(manifest);

        try
        {
            WalkResult walk = await _saveFolders.WalkAsync(folder, ct).ConfigureAwait(false);
            Snapshot snapshot = walk.Snapshot;
            if (snapshot.Presence == Presence.Missing)
            {
                return AsideCoverage.NotChecked;
            }

            Dictionary<string, ManifestFile> held = manifest.Files.ToDictionary(file => file.Path, WindowsPathComparer.Instance);
            foreach (FileEntry file in snapshot.Files)
            {
                if (!held.TryGetValue(file.RelativePath, out ManifestFile? entry) || entry.Length != file.Length)
                {
                    return AsideCoverage.NotCovered;
                }
            }

            Dictionary<string, string> expected = manifest.Files.ToDictionary(file => file.Path, file => file.Sha256, WindowsPathComparer.Instance);
            HashResult hashed = await _hasher.FillAsync(snapshot, expected, null, ct).ConfigureAwait(false);
            if (hashed.Mismatch)
            {
                return AsideCoverage.NotCovered;
            }

            // The walk leaves a top-level .savegamebunker entry out (OD12) and steps over links, so the safety copy never
            // held them either: content that was not compared is not covered, and the folder stays. A file known to be
            // uncovered has already returned above.
            bool leftOut = walk.SkippedLinks || walk.Notes.Any(note => note.Kind == BackupNoteKind.LeftOutFolder);
            return leftOut || hashed.Filled is null || snapshot.Unreadable.Count > 0 ? AsideCoverage.NotChecked : AsideCoverage.Covered;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return AsideCoverage.NotChecked;
        }
    }
}
