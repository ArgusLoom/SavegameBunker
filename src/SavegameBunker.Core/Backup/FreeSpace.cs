namespace SavegameBunker.Core.Backup;

/// <summary>
/// The free space of the volume a path is on, for display only: never a decision input, and volume type
/// is never a rule (SPEC "Backup destination"). Ported from v1's <c>TryGetAvailableFreeSpace</c>, with
/// the rules that make it quiet spelled out.
/// </summary>
public static class FreeSpace
{
    /// <summary>
    /// The free bytes for the volume of <paramref name="path"/>, or null when unknown: an empty,
    /// whitespace or relative path, a UNC path (<see cref="DriveInfo"/> does not support one, and a
    /// share is a real destination, so no connection is attempted), an unmounted drive, or any other
    /// failure. Null means "show nothing", never an error. It asks the volume root, so the folder need not
    /// exist, and it creates nothing.
    /// </summary>
    /// <param name="path">The backup folder as resolved; it need not exist.</param>
    public static long? TryGet(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            if (!Path.IsPathFullyQualified(path))
            {
                return null;
            }

            string? root = Path.GetPathRoot(path);
            if (string.IsNullOrEmpty(root) || root.StartsWith(@"\\", StringComparison.Ordinal))
            {
                return null;
            }

            return new DriveInfo(root).AvailableFreeSpace;
        }
#pragma warning disable CA1031 // A display-only probe: every failure means "unknown", and none may reach the caller.
        catch (Exception)
#pragma warning restore CA1031
        {
            return null;
        }
    }
}
