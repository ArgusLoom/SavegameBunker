using SavegameBunker.App.Properties;

namespace SavegameBunker.App.ViewModels;

/// <summary>What the player was doing when something unexpected failed.</summary>
internal enum CrashActivity
{
    /// <summary>An action of the window: the failure reached the message loop.</summary>
    Action,

    /// <summary>Work behind the window: a background task, an operation or a step of the start.</summary>
    Background,
}

/// <summary>
/// The text and the dialog of an unexpected error, written for the player and never for the developer (BHV-UI-057, BHV-UI-061): what was
/// going on, the failure's own innermost message, and the reassurance that the app still runs. No stack frame and no type name reach
/// it; those go to the log, which the dialog's Open log folder opens.
/// </summary>
internal static class CrashReport
{
    /// <summary>The lines of the report: the activity, the innermost message (or that there is none) and the reassurance.</summary>
    public static IReadOnlyList<string> Body(Exception exception, CrashActivity activity)
    {
        ArgumentNullException.ThrowIfNull(exception);
        string message = exception.GetBaseException().Message.Trim();
        return
        [
            activity == CrashActivity.Action ? Strings.Crash_WhileAction : Strings.Crash_WhileBackground,
            message.Length == 0 ? Strings.Crash_NoDetail : message,
            Strings.Crash_Reassurance,
        ];
    }

    /// <summary>
    /// The dialog (UI-SPEC section 9): Open log folder runs <paramref name="openLogFolder"/> and leaves the dialog open, and Close, the default,
    /// dismisses it. The muted closing sentence points at the log.
    /// </summary>
    public static DialogRequest Request(Exception exception, CrashActivity activity, Action openLogFolder)
    {
        ArgumentNullException.ThrowIfNull(openLogFolder);
        return new DialogRequest(
            Strings.Crash_Title,
            DialogSeverity.Error,
            Body(exception, activity),
            [
                new DialogButton("details", Strings.Crash_OpenLogFolder, Closes: false, Run: openLogFolder),
                new DialogButton("close", Strings.Crash_Close, IsDefault: true, IsDismiss: true),
            ],
            Note: Strings.Crash_Hint);
    }
}
