#pragma warning disable CA1822 // Red stub: the members read nothing yet.
namespace SavegameBunker.App.ViewModels;

/// <summary>What the player was doing when something unexpected failed.</summary>
internal enum CrashActivity
{
    /// <summary>An action of the window: the failure reached the message loop.</summary>
    Action,

    /// <summary>Work behind the window: a background task, an operation or a step of the start.</summary>
    Background,
}

/// <summary>The text and the dialog of an unexpected error, written for the player and never for the developer (BHV-UI-061).</summary>
internal static class CrashReport
{
    /// <summary>The lines of the report.</summary>
    public static IReadOnlyList<string> Body(Exception exception, CrashActivity activity) => [];

    /// <summary>The dialog: Show details runs <paramref name="showDetails"/> and leaves it open, Close dismisses.</summary>
    public static DialogRequest Request(Exception exception, CrashActivity activity, Action showDetails) =>
        new(string.Empty, DialogSeverity.Error, [], []);
}
