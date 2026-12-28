using System.Runtime.InteropServices;
using System.Windows;

namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// The rectangle of each connected screen. WPF tells only the primary screen and the rectangle around all of them, and that one holds
/// corners no screen shows when the screens differ in size, so the place of the window is checked against these (BHV-UI-220).
/// </summary>
internal static class Screens
{
    /// <summary>
    /// The screens, scaled from pixels to the units of <paramref name="virtualScreen"/>, the rectangle around all of them as WPF measures
    /// it. That rectangle alone when Windows names no screen.
    /// </summary>
    public static IReadOnlyList<Rect> InUnitsOf(Rect virtualScreen)
    {
        List<Rect> pixels = [];
        NativeMethods.EnumDisplayMonitors(
            IntPtr.Zero,
            IntPtr.Zero,
            (IntPtr _, IntPtr _, ref NativeRect bounds, IntPtr _) =>
            {
                pixels.Add(new Rect(new Point(bounds.Left, bounds.Top), new Point(bounds.Right, bounds.Bottom)));
                return true;
            },
            IntPtr.Zero);
        return Scale(pixels, virtualScreen);
    }

    /// <summary>Scales <paramref name="pixels"/> so that the rectangle around them becomes <paramref name="virtualScreen"/>.</summary>
    internal static IReadOnlyList<Rect> Scale(IReadOnlyList<Rect> pixels, Rect virtualScreen)
    {
        Rect all = pixels.Aggregate(Rect.Empty, Rect.Union);
        if (all.IsEmpty || all.Width <= 0 || all.Height <= 0)
        {
            return [virtualScreen];
        }

        double x = virtualScreen.Width / all.Width;
        double y = virtualScreen.Height / all.Height;
        return
        [
            .. pixels.Select(screen => new Rect(
                virtualScreen.Left + ((screen.Left - all.Left) * x),
                virtualScreen.Top + ((screen.Top - all.Top) * y),
                screen.Width * x,
                screen.Height * y)),
        ];
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool MonitorCallback(IntPtr monitor, IntPtr deviceContext, ref NativeRect bounds, IntPtr data);

    private static class NativeMethods
    {
        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool EnumDisplayMonitors(IntPtr deviceContext, IntPtr clip, MonitorCallback callback, IntPtr data);
    }
}
