using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>
/// The shipped window over the shipped view models and a <see cref="FakeEngine"/>, shown off screen. Create it on the
/// STA thread (<c>host.InvokeAsync</c>); <see cref="ManualDispatcher"/> carries the clock hop, so a test drains it with
/// <see cref="SettleAsync"/> and nothing changes behind its back.
/// </summary>
internal sealed class WindowRig : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private WindowRig(FakeEngine engine, ManualDispatcher ui, ShellViewModel shell, MainWindow window)
    {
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

    /// <summary>The window.</summary>
    public MainWindow Window { get; }

    /// <summary>Opens the window over <paramref name="engine"/>, loads the catalog and, with <paramref name="settle"/>, waits for the first sweep.</summary>
    public static async Task<WindowRig> OpenAsync(FakeEngine engine, bool settle = true, FakePlatform? platform = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        var ui = new ManualDispatcher();
        ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", platform);
        var window = new MainWindow(shell);
        Visuals.ShowOffScreen(window);
        var rig = new WindowRig(engine, ui, shell, window);
        await shell.LoadAsync(TestContext.Current.CancellationToken);
        ui.RunPending();
        if (settle)
        {
            await engine.Queue.Drained.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        }

        await rig.SettleAsync();
        return rig;
    }

    /// <summary>Runs what the view models posted and lets WPF finish binding and layout.</summary>
    public async Task SettleAsync()
    {
        Ui.RunPending();
        await Visuals.SettleAsync(Window);
        Ui.RunPending();
        await Visuals.SettleAsync(Window);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Window.Close();
        Shell.Dispose();
    }
}
