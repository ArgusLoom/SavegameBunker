using System.Windows;
using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// The two places an unexpected failure can surface once the window exists: the message loop of the window thread and a task that
/// faulted with nobody awaiting it. Both go to one report and neither ends the app (BHV-UI-057). It lives in Infrastructure because the
/// dispatcher's event arguments are the one thing in it the rest of the app may not name.
/// </summary>
internal static class UnexpectedErrorHooks
{
    /// <summary>
    /// Subscribes both. <paramref name="report"/> may be called from any thread and must not throw; a report that does anyway is
    /// swallowed here, because a failure while reporting a failure has nobody left to tell.
    /// </summary>
    public static void Attach(Application application, Action<Exception, CrashActivity> report)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(report);
        application.DispatcherUnhandledException += (_, args) =>
        {
            args.Handled = true;
            Safely(report, args.Exception, CrashActivity.Action);
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            args.SetObserved();
            Safely(report, args.Exception, CrashActivity.Background);
        };
    }

#pragma warning disable CA1031
    private static void Safely(Action<Exception, CrashActivity> report, Exception exception, CrashActivity activity)
    {
        try
        {
            report(exception, activity);
        }
        catch (Exception)
        {
            // Nothing left to tell the player; the failure was logged before the dialog was tried.
        }
    }
#pragma warning restore CA1031
}
