using System.Globalization;
using System.Text;
using System.Windows;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core;
using SavegameBunker.Core.Logging;

namespace SavegameBunker.App;

/// <summary>
/// The application object and the only composition root: it builds the engine through
/// <see cref="AppComposition.CreateEngine()"/>, news the view models and shows the main window.
/// </summary>
public sealed partial class App : Application
{
    // Held for the whole run: the handle is the single-instance protection (CAT-06), and OnExit
    // closes it. Null in a copy that was turned away.
    private SingleInstanceGuard? _guard;
    private EngineServices? _engine;

    // The settings of this run and the log; null in a copy that was turned away, which writes neither (CAT-06).
    private SettingsKeeper? _settings;
    private FileLog? _log;

    // The marker write started at startup. OnExit waits for it before clearing the marker, so a fast
    // close cannot let the write land after the clear and leave a stale path behind.
    private Task? _recordTask;

    // The ordered start (games list, recovery, reports, check, reminder), begun after the window is shown. The shell observes it:
    // a fault reaches the window's status text, and the task itself never throws.
    private Task? _startTask;

    // Owns the minute timer of the relative times; stopped in OnExit.
    private ShellViewModel? _shell;

    /// <summary>
    /// True for an App that only lends its resources (the theme, the controls, the styles) to a host that shows single windows,
    /// such as the test host. WPF raises Startup from the Application constructor as soon as the dispatcher runs, so without this
    /// the host would run the whole start: the per-user log, settings and single-instance guard of the machine.
    /// </summary>
    internal bool ResourcesOnly { get; init; }

    /// <inheritdoc />
    /// <remarks>
    /// The try/catch is a last resort for genuinely unexpected failures, not the normal error route:
    /// no window exists yet, so the failure is shown through <see cref="StartupErrorBox"/> (OD22)
    /// and the process exits with code 1.
    /// </remarks>
    protected override void OnStartup(StartupEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (ResourcesOnly)
        {
            return;
        }

        // The first line of the start: the one figure the log keeps for the 1-second target is measured from here (APP-11, BHV-UI-231).
        long startedAt = TimeProvider.System.GetTimestamp();
        try
        {
            base.OnStartup(e);

            AppServices services = AppComposition.CreateServices();
            EngineServices engine = services.Engine;
            var catalogPath = engine.Catalog.ResolveCatalogPath(e.Args);

            // CAT-06: before any window exists, so a second copy never flashes one. The notice names the
            // games list the first copy has open; a refused copy neither writes nor clears the marker.
            var guard = SingleInstanceGuard.TryAcquire(SingleInstanceGuard.MutexNameForCurrentUser());
            if (guard is null)
            {
                var open = engine.Catalog.ReadOpenCatalogMarker();
                StartupErrorBox.ShowWarning(
                    Strings.SecondInstanceCaption,
                    open is null
                        ? Strings.SecondInstanceTextNoCatalog
                        : string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.SecondInstanceText), open));
                Shutdown(0);
                return;
            }

            _guard = guard;
            _engine = engine;
            _log = services.Log;

            // The place of the window must be known before it appears, so the file is read here, after the guard and before any window,
            // and the start goes on with the defaults when the disk takes longer than the bound (T-07-49). It never chooses which
            // games list loads (OD2).
            SettingsKeeper settings = Task.Run(() => SettingsKeeper.LoadAsync(services.Settings, services.Log, SettingsKeeper.LoadBound, TimeProvider.System, CancellationToken.None))
                .GetAwaiter()
                .GetResult();
            _settings = settings;

            // The indigo tokens of the Windows light or dark setting, in place before the first window is created.
            ThemeTokens.Attach(this);

            // Not awaited here, so the window is not delayed; OnExit observes it. It never throws, and its
            // failure only drops the path from a later notice.
            _recordTask = engine.Catalog.RecordOpenCatalogAsync(catalogPath, CancellationToken.None);

            // The window shows first and the catalog is read afterwards; the view model attaches its queue
            // bridge in its constructor, before any operation can start.
            var gate = new CommandGate();
            var dialogs = DialogHost.ForCurrentThread(gate);
            var shell = new ShellViewModel(new ShellEngine(engine, AppComposition.JournalsFolder), WpfDispatcher.ForCurrentThread(), TimeProvider.System, catalogPath, new ShellPlatform(), gate, dialogs, settings, services.Log);
            shell.MarkerTask = _recordTask;
            _shell = shell;
            var window = new MainWindow(shell, dialogs);
            window.NoteStart(startedAt);
            MainWindow = window;
            MainWindow.Show();

            // From here an unexpected failure is a dialog, not the end of the app (BHV-UI-057): one that reaches the message loop and one
            // that a task faulted with and nobody awaited. Before this point the start has its own error box below.
            UnexpectedErrorHooks.Attach(this, shell.ReportUnexpected);
            _startTask = shell.StartAsync();
        }
        catch (Exception ex)
        {
            StartupErrorBox.Show(
                Strings.StartupFailedCaption,
                string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.StartupFailedText), ex.Message));
            Shutdown(1);
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Clears the open-catalog marker, so a later second copy does not name this run's catalog, saves the settings and flushes the log,
    /// then closes the guard. The marker clear waits for the startup write to finish. All of it runs on the pool so the UI
    /// synchronization context cannot deadlock it, and it is bounded by one 2 second wait, so exit never hangs on a stuck disk and a
    /// failed save or a slow log never keeps the window open. The guard is closed whatever any of it does. A copy that was turned away
    /// holds no guard and never touches the marker, the settings or the log.
    /// </remarks>
    protected override void OnExit(ExitEventArgs e)
    {
        _shell?.Dispose();
        if (_guard is not null)
        {
            var engine = _engine!;
            var recorded = _shell?.MarkerTask ?? _recordTask;
            SettingsKeeper? settings = _settings;
            FileLog? log = _log;
            try
            {
                Task.Run(async () =>
                    {
                        await Task.WhenAll(ClearMarkerAsync(engine, recorded), SaveSettingsAsync(settings)).ConfigureAwait(false);
                        if (log is not null)
                        {
                            await log.FlushAsync().ConfigureAwait(false);
                        }
                    })
                    .WaitAsync(TimeSpan.FromSeconds(2), TimeProvider.System)
                    .GetAwaiter()
                    .GetResult();
            }
            catch (TimeoutException)
            {
                // Exit must not hang on a stuck disk; a stale marker is accepted.
            }
            catch (Exception)
            {
                // A marker that could not be cleared only names a stale path in a later notice.
            }
            finally
            {
                _guard.Dispose();
                _guard = null;
            }
        }

        base.OnExit(e);
    }

    // Each part of the exit ends alone: the failure of one is a stale marker or an unsaved window, never a reason to skip the rest.
#pragma warning disable CA1031
    private static async Task ClearMarkerAsync(EngineServices engine, Task? recorded)
    {
        try
        {
            if (recorded is not null)
            {
                await recorded.ConfigureAwait(false);
            }

            await engine.Catalog.ClearOpenCatalogMarkerAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // A marker that could not be cleared only names a stale path in a later notice.
        }
    }

    private static async Task SaveSettingsAsync(SettingsKeeper? settings)
    {
        if (settings is null)
        {
            return;
        }

        try
        {
            await settings.SaveAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // SaveAsync names its own failures in the log; one that escapes it is not worth more than an unsaved window.
        }
    }
#pragma warning restore CA1031
}
