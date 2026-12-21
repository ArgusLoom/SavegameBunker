using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Operations;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>
/// A shell over the real engine on a temp world, with a manual dispatcher, fake dialogs and a fake platform. The tests of the flows that
/// write the games list or move archives use it, so a refusal or a copy is proven on real files and not on a script.
/// </summary>
internal sealed class WorldRig : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private WorldRig(AppWorld world, Func<IShellEngine, IShellEngine>? wrap)
    {
        World = world;
        IShellEngine real = new ShellEngine(world.Engine);
        Engine = wrap?.Invoke(real) ?? real;
        Ui = new ManualDispatcher();
        Gate = new CommandGate();
        Dialogs = new FakeDialogs(Gate);
        Platform = new FakePlatform();
        Shell = ShellRig.Create(Engine, Ui, TimeProvider.System, world.CatalogPath, Platform, Gate, Dialogs, null, world.Log);
    }

    /// <summary>The temp world: games, save folders, backup root and games list.</summary>
    public AppWorld World { get; }

    /// <summary>The adapter over the real engine, or the wrapper a test put around it.</summary>
    public IShellEngine Engine { get; }

    /// <summary>The dispatcher the view models post to; <see cref="UntilAsync"/> runs it.</summary>
    public ManualDispatcher Ui { get; }

    /// <summary>The one command gate.</summary>
    public CommandGate Gate { get; }

    /// <summary>The dialogs asked, with their scripted answers.</summary>
    public FakeDialogs Dialogs { get; }

    /// <summary>The picker and the drive facts.</summary>
    public FakePlatform Platform { get; }

    /// <summary>The shell under test.</summary>
    public ShellViewModel Shell { get; }

    /// <summary>The bytes of the games list as they are on disk now.</summary>
    public byte[] CatalogBytes => File.ReadAllBytes(World.CatalogPath);

    /// <summary>Opens a rig over <paramref name="world"/> and loads its games list; the rig owns the world. <paramref name="wrap"/> may put a decorator around the engine.</summary>
    public static async Task<WorldRig> OpenAsync(AppWorld world, Func<IShellEngine, IShellEngine>? wrap = null)
    {
        var rig = new WorldRig(world, wrap);
        await rig.Shell.LoadAsync(TestContext.Current.CancellationToken);
        await rig.UntilAsync(() => rig.Shell.Rows.Rows.Count > 0 && rig.Engine.Queue.Current.Phase == QueuePhase.Idle);
        return rig;
    }

    /// <summary>Runs what the view models posted until <paramref name="condition"/> holds, or fails the test after a minute.</summary>
    public async Task UntilAsync(Func<bool> condition)
    {
        DateTime stop = DateTime.UtcNow + Timeout;
        while (true)
        {
            Ui.RunPending();
            if (condition())
            {
                return;
            }

            Assert.True(DateTime.UtcNow < stop, "The condition did not become true in time.");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Backs up every game of the list, one after the other, through the commands of the shell, and waits until each row reads as current.</summary>
    public async Task BackUpAllAsync()
    {
        foreach (RowViewModel row in Shell.Rows.Rows.ToArray())
        {
            Shell.Rows.SelectedRow = row;
            await UntilAsync(() => Shell.BackUpCommand.CanExecute(null));
            Shell.BackUpCommand.Execute(null);
            await Shell.FlowTask.WaitAsync(Timeout, TestContext.Current.CancellationToken);
            await UntilAsync(() => Engine.Queue.Current.Phase == QueuePhase.Idle && row.State.Kind == GameStateKind.Current);
        }
    }

    /// <summary>Waits until no operation runs and every checked state has arrived.</summary>
    public Task IdleAsync() => UntilAsync(() => Engine.Queue.Current.Phase == QueuePhase.Idle);

    /// <inheritdoc />
    public void Dispose()
    {
        Shell.Dispose();
        World.Dispose();
    }
}
