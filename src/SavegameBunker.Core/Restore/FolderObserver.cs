namespace SavegameBunker.Core.Restore;

/// <summary>
/// The one rule for whether a restore folder is there (RST-07 inputs L, O, N and T). The engine and startup recovery
/// (plan 05-09) both call <see cref="Observe"/>, so a failure inside a running restore and a later start cannot disagree
/// about the same disk.
/// </summary>
/// <remarks>
/// Built on <c>File.GetAttributes</c>, never <see cref="Directory.Exists(string)"/>. <see cref="Directory.Exists(string)"/> returns
/// false both when access is denied and when a file sits at the path, and either of those read as
/// <see cref="FolderPresence.Absent"/> would let a decision delete the only copy of the saves. The 05-01 presence
/// definition is: a directory is <see cref="FolderPresence.Present"/>; a file at the path, an access denial, an I/O
/// error or a missing parent is <see cref="FolderPresence.Unknown"/>; only not-found with a parent that is a directory
/// is <see cref="FolderPresence.Absent"/>.
/// </remarks>
internal static class FolderObserver
{
    /// <summary>What is at <paramref name="path"/>, by the 05-01 presence definition.</summary>
    /// <param name="path">The save folder or one of its three restore siblings.</param>
    internal static FolderPresence Observe(string path)
    {
        try
        {
            FileAttributes attributes = File.GetAttributes(path);
            return (attributes & FileAttributes.Directory) != 0 ? FolderPresence.Present : FolderPresence.Unknown;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return ParentIsDirectory(path) ? FolderPresence.Absent : FolderPresence.Unknown;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return FolderPresence.Unknown;
        }
    }

    // Absent only when the parent itself is a directory. A missing parent, a file where the parent belongs, or a parent
    // that cannot be read is Unknown: the path was not found, but not in the sense the table calls absent.
    private static bool ParentIsDirectory(string path)
    {
        string? parent = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(parent))
        {
            return false;
        }

        try
        {
            return (File.GetAttributes(parent) & FileAttributes.Directory) != 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
