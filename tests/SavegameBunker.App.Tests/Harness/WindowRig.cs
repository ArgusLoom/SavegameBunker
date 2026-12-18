using System.Windows;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Logging;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>
/// The shipped window over the shipped view models and a <see cref="FakeEngine"/>, shown off screen. Create it on the
/// STA thread (<c>host.InvokeAsync</c>); <see cref="ManualDispatcher"/> carries the clock hop, so a test drains it with
/// <see cref="SettleAsync"/> and nothing changes behind its back.
/// </summary>
internal sealed class WindowRig : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private WindowRig(FakeEngine engine, ManualDispatcher ui, ShellViewModel shell, MainWindow window, DialogHost dialogs, Size startSize)
    {
        StartSize = startSize;
        Dialogs = dialogs;
        Engine = engine;
        Ui = ui;
        Shell = shell;
        Window = window;
    }

    /// <summary>The fake engine behind the shell.</summary>
    public FakeEngine Engine { get; }

    /// <summary>The dispatcher the view models post to.</summary>
    public ManualDispatcher Ui { get; }

    /// <summary>The window's view model.</summary>
    public ShellViewModel Shell { get; }

    /// <summary>The shipped dialog host of the window.</summary>
    internal DialogHost Dialogs { get; }

    /// <summary>The window.</summary>
    public MainWindow Window { get; }

    /// <summary>The size the window asks for, read before it is shown: Windows cuts a shown window to the screen, and the CI screen is narrower than 1200.</summary>
    public Size StartSize { get; }

    /// <summary>Opens the window over <paramref name="engine"/>, loads the catalog and, with <paramref name="settle"/>, waits for the first sweep.</summary>
    public static async Task<WindowRig> OpenAsync(FakeEngine engine, bool settle = true, FakePlatform? platform = null, SettingsKeeper? settings = null, FileLog? log = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var dialogs = DialogHost.ForCurrentThread(gate);
        ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", platform, gate, dialogs, settings, log);
        var window = new MainWindow(shell, dialogs);
        var startSize = new Size(window.Width, window.Height);
        Visuals.ShowOffScreen(window);
        var rig = new WindowRig(engine, ui, shell, window, dialogs, startSize);
        await shell.LoadAsync(TestContext.Current.CancellationToken);
        ui.RunPending();
        if (settle)
        {
            await engine.Queue.Drained.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        }

        await rig.SettleAsync();
        return rig;
    }

    /// <summary>
    /// Opens the window like <see cref="OpenAsync"/> but starts nothing: no load, no sweep. A test of the start calls
    /// <c>Shell.StartAsync()</c> itself and looks at the window while a step is held.
    /// </summary>
    public static WindowRig OpenUnstarted(FakeEngine engine, FakePlatform? platform = null, SettingsKeeper? settings = null, FileLog? log = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var dialogs = DialogHost.ForCurrentThread(gate);
        ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", platform, gate, dialogs, settings, log);
        var window = new MainWindow(shell, dialogs);
        var startSize = new Size(window.Width, window.Height);
        Visuals.ShowOffScreen(window);
        return new WindowRig(engine, ui, shell, window, dialogs, startSize);
    }

    /// <summary>Runs what the view models posted and lets WPF finish binding and layout.</summary>
    public async Task SettleAsync()
    {
        Ui.RunPending();
        await Visuals.SettleAsync(Window);
        Ui.RunPending();
        await Visuals.SettleAsync(Window);
    }

    /// <summary>Pumps the dispatcher and the view models' posts until <paramref name="condition"/> holds, or fails the test after thirty seconds.</summary>
    public async Task UntilAsync(Func<bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        DateTime end = DateTime.UtcNow.AddSeconds(30);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "The condition did not come true in 30 seconds.");
            Ui.RunPending();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await SettleAsync();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // A test that closed the window itself has nothing left to close.
        if (Window.IsLoaded)
        {
            Window.CloseWithoutAsking();
        }

        Shell.Dispose();
    }
}
