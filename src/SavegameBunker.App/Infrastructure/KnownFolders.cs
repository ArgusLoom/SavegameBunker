using System.Runtime.InteropServices;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// Resolves the machine's Known Folders and hands them to Core as data (ARCH-07): Core never reads
/// the machine, so this is the only place that does.
/// </summary>
/// <remarks>
/// Documents is never <c>%USERPROFILE%\Documents</c>: OneDrive Known Folder Move relocates it
/// outside the user profile, and Saved Games is user-relocatable the same way. The BCL has no
/// <see cref="Environment.SpecialFolder"/> member for Saved Games, so <c>SHGetKnownFolderPath</c> is
/// the only correct way to resolve it. Classic <c>[DllImport]</c> is used because this is a single
/// one-off call and the extra ceremony <c>[LibraryImport]</c> needs for the
/// <c>REFKNOWNFOLDERID</c>/<c>PWSTR*</c> shape buys nothing here. Every import is pinned to
/// System32 so a planted shell32 or ole32 beside the exe is never loaded (T-02-04).
/// An unresolvable folder reaches Core as <see langword="null"/>, never as an empty string.
/// </remarks>
internal static class KnownFolders
{
    private static readonly Guid SavedGamesFolderId = new("4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4");

    /// <summary>Reads the five folders path templates expand from.</summary>
    public static KnownFolderValues Read() => new(
        Documents: NullIfEmpty(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
        SavedGames: ReadSavedGames(),
        AppData: Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        LocalAppData: Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        UserProfile: Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    private static string? ReadSavedGames()
    {
        int hr = NativeMethods.SHGetKnownFolderPath(SavedGamesFolderId, 0, IntPtr.Zero, out IntPtr path);
        try
        {
            return hr != 0 || path == IntPtr.Zero ? null : NullIfEmpty(Marshal.PtrToStringUni(path));
        }
        finally
        {
            // The shell allocates the string on the COM heap and the caller must free it whether
            // the call succeeds or not, or every resolution leaks unmanaged memory. Freeing zero is a no-op.
            NativeMethods.CoTaskMemFree(path);
        }
    }

    private static class NativeMethods
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int SHGetKnownFolderPath(
            [MarshalAs(UnmanagedType.LPStruct)] Guid rfid,
            uint dwFlags,
            IntPtr hToken,
            out IntPtr ppszPath);

        [DllImport("ole32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern void CoTaskMemFree(IntPtr pv);
    }
}
