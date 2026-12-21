using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Operations;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>
/// A shell over a <see cref="FakeEngine"/> with a manual dispatcher, scripted dialogs and a fake platform, for the tests of the flows of
/// the backup folder: it types a folder into the folder dialog, presses Use this folder and answers the offer with the button asked for.
/// </summary>
internal sealed class EngineRig : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    /// <summary>Creates the rig over <paramref name="engine"/>.</summary>
    public EngineRig(FakeEngine engine)
    {
        Engine = engine;
        Ui = new ManualDispatcher();
        Gate = new CommandGate();
        Dialogs = new FakeDialogs(Gate);
        Shell = ShellRig.Create(engine, Ui, TimeProvider.System, "C:/fake/games.json", new FakePlatform(), Gate, Dialogs);
    }

    /// <summary>The fake engine.</summary>
    public FakeEngine Engine { get; }

    /// <summary>The dispatcher the view models post to.</summary>
    public ManualDispatcher Ui { get; }

    /// <summary>The one command gate.</summary>
    public CommandGate Gate { get; }

    /// <summary>The dialogs asked, with their scripted answers.</summary>
    public FakeDialogs Dialogs { get; }

    /// <summary>The shell under test.</summary>
    public ShellViewModel Shell { get; }

    /// <summary>Loads the games list and waits until the rows are there and the queue is idle.</summary>
    public async Task StartAsync()
    {
        await Shell.LoadAsync(TestContext.Current.CancellationToken);
        await UntilAsync(() => Shell.Rows.Rows.Count > 0 && Engine.Queue.Current.Phase == QueuePhase.Idle);
    }

    /// <summary>Types <paramref name="folder"/> into the folder dialog and presses Use; the offer gets the button with the id <paramref name="offer"/>; other dialogs get their default.</summary>
    public void Answer(string folder, string offer) =>
        Dialogs.Answer = request =>
        {
            switch (request.Content)
            {
                case FolderChoiceViewModel choice:
                    choice.Folder = folder;
                    choice.Settled.GetAwaiter().GetResult();
                    Ui.RunPending();
                    return choice.UseState.IsEnabled ? "use" : "cancel";
                case CopyOfferViewModel:
                    return offer;
                default:
                    return request.DefaultId ?? request.DismissId;
            }
        };

    /// <summary>Presses Change backup folder and waits until the whole flow has ended.</summary>
    public async Task ChooseAsync()
    {
        Shell.ChooseBackupFolderCommand.Execute(null);
        await Shell.FlowTask.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Ui.RunPending();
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

    /// <inheritdoc />
    public void Dispose() => Shell.Dispose();
}
