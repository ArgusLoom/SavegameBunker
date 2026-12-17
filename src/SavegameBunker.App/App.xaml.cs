using System.Globalization;
using System.Text;
using System.Windows;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core;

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

    // The marker write started at startup. OnExit waits for it before clearing the marker, so a fast
    // close cannot let the write land after the clear and leave a stale path behind.
    private Task? _recordTask;

    // The ordered start (games list, recovery, reports, check, reminder), begun after the window is shown. The shell observes it:
    // a fault reaches the window's status text, and the task itself never throws.
    private Task? _startTask;

    // Owns the minute timer of the relative times; stopped in OnExit.
    private ShellViewModel? _shell;

    /// <inheritdoc />
    /// <remarks>
    /// The try/catch is a last resort for genuinely unexpected failures, not the normal error route:
    /// no window exists yet, so the failure is shown through <see cref="StartupErrorBox"/> (OD22)
    /// and the process exits with code 1.
    /// </remarks>
    protected override void OnStartup(StartupEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        try
        {
            base.OnStartup(e);

            var engine = AppComposition.CreateEngine();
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

            // The indigo tokens of the Windows light or dark setting, in place before the first window is created.
            ThemeTokens.Attach(this);

            // Not awaited here, so the window is not delayed; OnExit observes it. It never throws, and its
            // failure only drops the path from a later notice.
            _recordTask = engine.Catalog.RecordOpenCatalogAsync(catalogPath, CancellationToken.None);

            // The window shows first and the catalog is read afterwards; the view model attaches its queue
            // bridge in its constructor, before any operation can start.
            var gate = new CommandGate();
            var dialogs = DialogHost.ForCurrentThread(gate);
            var shell = new ShellViewModel(new ShellEngine(engine, AppComposition.JournalsFolder), WpfDispatcher.ForCurrentThread(), TimeProvider.System, catalogPath, new ShellPlatform(), gate, dialogs);
            _shell = shell;
            MainWindow = new MainWindow(shell, dialogs);
            MainWindow.Show();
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
    /// Clears the open-catalog marker first, so a later second copy does not name this run's catalog,
    /// then closes the guard. The clear waits for the startup write to finish, runs on the pool so the UI
    /// synchronization context cannot deadlock it, and is bounded so exit never hangs on a stuck disk.
    /// The guard is closed whatever the clear does. A copy that was turned away holds no guard and never
    /// touches the marker.
    /// </remarks>
    protected override void OnExit(ExitEventArgs e)
    {
        _shell?.Dispose();
        if (_guard is not null)
        {
            var engine = _engine!;
            var recorded = _recordTask;
            try
            {
                Task.Run(async () =>
                    {
                        if (recorded is not null)
                        {
                            await recorded.ConfigureAwait(false);
                        }

                        await engine.Catalog.ClearOpenCatalogMarkerAsync(CancellationToken.None).ConfigureAwait(false);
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
}
