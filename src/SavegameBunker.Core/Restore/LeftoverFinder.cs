using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Restore;

/// <summary>
/// Reports the restore leftovers that already sit beside one save folder (RST-10, research D13). It never deletes
/// them: v1 swept <c>-tmp-</c> siblings, and v2 only names what is still there.
/// </summary>
internal static class LeftoverFinder
{
    /// <summary>
    /// The sibling directories of <paramref name="target"/> whose name starts with the save folder's leaf plus one of
    /// <see cref="RestorePlan"/>'s three markers, except the three names of the restore <paramref name="ownRestoreId"/>.
    /// An empty list when the parent cannot be listed: a report never fails a restore. A sibling of another game is not
    /// a name of this leaf, so it is never returned.
    /// </summary>
    /// <param name="target">The save folder the restore acts on.</param>
    /// <param name="ownRestoreId">The running restore's id; its own three folders are not leftovers it found.</param>
    internal static IReadOnlyList<LeftoverFolder> FindSiblings(string target, string ownRestoreId)
    {
        string? parent = Path.GetDirectoryName(target);
        if (string.IsNullOrEmpty(parent))
        {
            return [];
        }

        string leaf = Path.GetFileName(Path.TrimEndingDirectorySeparator(target));
        (string Prefix, LeftoverKind Kind)[] markers =
        [
            (leaf + RestorePlan.StagingMarker, LeftoverKind.Staging),
            (leaf + RestorePlan.OldMarker, LeftoverKind.Old),
            (leaf + RestorePlan.TrashMarker, LeftoverKind.Trash),
        ];
        HashSet<string> own = new(WindowsPathComparer.Instance)
        {
            leaf + RestorePlan.StagingMarker + ownRestoreId,
            leaf + RestorePlan.OldMarker + ownRestoreId,
            leaf + RestorePlan.TrashMarker + ownRestoreId,
        };

        List<string> entries;
        try
        {
            entries = [.. Directory.EnumerateDirectories(parent)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        List<LeftoverFolder> found = [];
        foreach (string path in entries)
        {
            string name = Path.GetFileName(path);
            if (own.Contains(name))
            {
                continue;
            }

            foreach ((string prefix, LeftoverKind kind) in markers)
            {
                if (name.Length > prefix.Length && WindowsPathComparer.Instance.Equals(name[..prefix.Length], prefix))
                {
                    found.Add(new LeftoverFolder(path, kind));
                    break;
                }
            }
        }

        return found;
    }
}
