using System.Runtime.InteropServices;

namespace SavegameBunker.App;

/// <summary>
/// The one way to show a message before any window exists (OD22). It calls <c>MessageBoxW</c>
/// directly, so it needs no running dispatcher and never touches the WPF message box, which the
/// UI ban list (plan 02-03) forbids in the App.
/// </summary>
/// <remarks>
/// It sits at the App root on purpose, outside <c>Views/</c> and <c>Infrastructure/</c>, so no
/// ban exemption covers it; plan 02-04 names this file in its P/Invoke allowlist test. The import
/// is pinned to System32 so a planted user32 beside the exe is never loaded (T-02-04).
/// </remarks>
internal static class StartupErrorBox
{
    private const uint MbOk = 0x00000000;
    private const uint MbIconError = 0x00000010;
    private const uint MbIconWarning = 0x00000030;

    /// <summary>Shows <paramref name="text"/> in a modal error box with no owner window.</summary>
    internal static void Show(string caption, string text) =>
        _ = NativeMethods.MessageBoxW(IntPtr.Zero, text, caption, MbOk | MbIconError);

    /// <summary>
    /// Shows <paramref name="text"/> in a modal warning box with an OK button and no owner window. The
    /// second-copy notice uses it (CAT-06): the same imported function as <see cref="Show"/>, so there is
    /// still one P/Invoke and one exempt file.
    /// </summary>
    internal static void ShowWarning(string caption, string text) =>
        _ = NativeMethods.MessageBoxW(IntPtr.Zero, text, caption, MbOk | MbIconWarning);

    private static class NativeMethods
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        internal static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);
    }
}
