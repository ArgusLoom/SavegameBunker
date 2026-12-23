using System.IO;
using System.Security;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// Which drag payload names a save folder (APP-13, UI-SPEC section 5), as in v1: exactly one existing folder. A shortcut is a file, so
/// it is refused without its target being looked up.
/// </summary>
internal static class DropFolder
{
    /// <summary>
    /// True only when <paramref name="paths"/> holds exactly one existing folder; <paramref name="directory"/> is that path then, else
    /// empty. It reads the disk, so it is not for the UI thread. A path that cannot be looked at is no folder.
    /// </summary>
    public static bool TrySingleExistingDirectory(string[]? paths, out string directory)
    {
        directory = string.Empty;
        if (paths is not [var path] || string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            if (!Directory.Exists(path))
            {
                return false;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or SecurityException)
        {
            return false;
        }

        directory = path;
        return true;
    }
}
