using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// RST-07 to RST-09 over the real engine: an interrupted restore built on disk with a real journal and real archives, answered through
/// the window's own flow. The actions of rows R3, R8 and R10 run for real, so what is proven is the save folder and the journal, not a
/// script. Every folder is under the temp folder of the test.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class RecoveryEngineTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(120);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static (ShellViewModel Shell, ManualDispatcher Ui, FakeDialogs Dialogs, FakePlatform Platform, ShellEngine Engine) Create(AppWorld world)
    {
        var engine = new ShellEngine(world.Engine, world.JournalsFolder());
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        var platform = new FakePlatform();
        return (ShellRig.Create(engine, ui, TimeProvider.System, world.CatalogPath, platform, gate, dialogs), ui, dialogs, platform, engine);
    }

    private static async Task UntilAsync(ManualDispatcher ui, Func<bool> condition)
    {
        DateTime end = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "The condition did not come true in two minutes.");
            ui.RunPending();
            await Task.Delay(1, Ct);
        }

        ui.RunPending();
    }

    private static async Task FinishAsync(Task start, ManualDispatcher ui, ShellEngine engine)
    {
        await UntilAsync(ui, () => start.IsCompleted);
        await start;
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        await UntilAsync(ui, () => engine.Queue.Current.Phase == QueuePhase.Idle);
    }


    private static string[] Journals(AppWorld world) =>
        Directory.Exists(world.JournalsFolder()) ? [.. Directory.EnumerateFiles(world.JournalsFolder())] : [];

    private static void Answer(FakeDialogs dialogs, string id) => dialogs.Answer = request => request.Buttons.Any(button => button.Id == id) || request.Content is RecoveryDialogViewModel ? id : request.DismissId;

    [Fact]
    [Trait("Behavior", "BHV-UI-188")]
    public async Task Finish_restore_of_a_mid_swap_puts_the_backup_in_place_and_the_journal_is_gone()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        InterruptedScene scene = await world.ArrangeAsync("alpha", new InterruptedLayout(Live: false, Old: true, Staging: true, Trash: false), extractStaging: true);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _, ShellEngine engine) = Create(world);
        Answer(dialogs, RecoveryDialogViewModel.FinishId);

        await FinishAsync(shell.StartAsync(), ui, engine);

        DialogRequest request = Assert.Single(dialogs.Requests);
        RecoveryDialogViewModel content = Assert.IsType<RecoveryDialogViewModel>(request.Content);
        Assert.Equal(["finish", "putback"], content.Cards.Select(card => card.Id).ToArray());
        Assert.NotNull(content.SafeText);
        Assert.Equal(InterruptedRestore.NewFiles, InterruptedRestore.Tree(world.SaveFolder("alpha")));
        Assert.Empty(Journals(world));
        Assert.False(Directory.Exists(scene.Plan.Old));
        Assert.False(shell.Rows.Find(GameId.Create("alpha")!)!.RestoreLocked);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-188")]
    public async Task Put_old_saves_back_of_a_mid_swap_returns_the_saves_from_before_and_the_journal_is_gone()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        await world.ArrangeAsync("alpha", new InterruptedLayout(Live: false, Old: true, Staging: true, Trash: false), extractStaging: true);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _, ShellEngine engine) = Create(world);
        Answer(dialogs, RecoveryDialogViewModel.PutBackId);

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Single(dialogs.Requests);
        Assert.Equal(InterruptedRestore.OldFiles, InterruptedRestore.Tree(world.SaveFolder("alpha")));
        Assert.Empty(Journals(world));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-188")]
    public async Task Put_old_saves_back_with_only_the_staging_folder_left_uses_the_verified_safety_archive()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        await world.ArrangeAsync("alpha", new InterruptedLayout(Live: false, Old: false, Staging: true, Trash: false));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _, ShellEngine engine) = Create(world);
        Answer(dialogs, RecoveryDialogViewModel.PutBackId);

        await FinishAsync(shell.StartAsync(), ui, engine);

        RecoveryDialogViewModel content = Assert.IsType<RecoveryDialogViewModel>(Assert.Single(dialogs.Requests).Content);
        Assert.Equal(["putback"], content.Cards.Select(card => card.Id).ToArray());
        Assert.Equal(InterruptedRestore.OldFiles, InterruptedRestore.Tree(world.SaveFolder("alpha")));
        Assert.Empty(Journals(world));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-188")]
    public async Task Put_old_saves_back_with_only_the_trash_folder_left_returns_the_saves_from_before()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        await world.ArrangeAsync("alpha", new InterruptedLayout(Live: false, Old: false, Staging: false, Trash: true));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _, ShellEngine engine) = Create(world);
        Answer(dialogs, RecoveryDialogViewModel.PutBackId);

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Single(dialogs.Requests);
        Assert.Equal(InterruptedRestore.OldFiles, InterruptedRestore.Tree(world.SaveFolder("alpha")));
        Assert.Empty(Journals(world));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-191")]
    public async Task Keep_the_folders_removes_the_journal_leaves_every_folder_and_the_leftover_is_shown_in_the_pane()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        InterruptedScene scene = await world.ArrangeAsync("alpha", new InterruptedLayout(Live: false, Old: true, Staging: false, Trash: false));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _, ShellEngine engine) = Create(world);
        Answer(dialogs, RecoveryDialogViewModel.KeepId);

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Empty(Journals(world));
        Assert.Equal(InterruptedRestore.OldFiles, InterruptedRestore.Tree(scene.Plan.Old));
        RowViewModel row = shell.Rows.Find(GameId.Create("alpha")!)!;
        Assert.Equal([scene.Plan.Old], row.Leftovers.Select(left => left.Path).ToArray());
        Assert.False(row.RestoreLocked);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-191")]
    public async Task Not_now_leaves_the_disk_alone_and_a_backup_of_the_game_still_leaves_its_Restore_off()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        InterruptedScene scene = await world.ArrangeAsync("alpha", new InterruptedLayout(Live: true, Old: true, Staging: false, Trash: false), safety: false);
        string journal = Assert.Single(Journals(world));
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, _, ShellEngine engine) = Create(world);

        await FinishAsync(shell.StartAsync(), ui, engine);

        Assert.Single(dialogs.Requests);
        Assert.Equal([journal], Journals(world));
        Assert.Equal(InterruptedRestore.OldFiles, InterruptedRestore.Tree(scene.Plan.Old));
        RowViewModel row = shell.Rows.Find(GameId.Create("alpha")!)!;
        shell.Rows.SelectOnly(row.Id);
        ui.RunPending();
        Assert.False(row.CanRestore);
        Assert.Equal(Strings.Reason_RestoreOpen, row.RestoreDisabledReason);
        Assert.True(row.CanBackUp);

        shell.BackUpCommand.Execute(null);
        await FinishAsync(Task.CompletedTask, ui, engine);
        await UntilAsync(ui, () => Directory.Exists(world.BackupRoot) && Directory.EnumerateFiles(world.BackupRoot, "*.zip", SearchOption.AllDirectories).Any());
        await FinishAsync(Task.CompletedTask, ui, engine);

        Assert.False(row.CanRestore);
        Assert.Equal(Strings.Reason_RestoreOpen, row.RestoreDisabledReason);
        Assert.Equal([journal], Journals(world));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-192")]
    public async Task An_unreadable_journal_is_reported_with_the_draft_text_and_left_untouched_and_Open_folder_opens_the_journals_folder()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        await world.WriteUnreadableJournalAsync();
        string[] before = Journals(world);
        (ShellViewModel shell, ManualDispatcher ui, FakeDialogs dialogs, FakePlatform platform, ShellEngine engine) = Create(world);

        await FinishAsync(shell.StartAsync(), ui, engine);

        DialogRequest request = Assert.Single(dialogs.Requests);
        Assert.Equal([Strings.Recovery_Unreadable_Body], request.Body);
        request.Buttons.Single(button => button.Id == RecoveryDialogViewModel.OpenId).Run!();
        await shell.OpenTask.WaitAsync(Timeout, Ct);
        Assert.Equal([world.JournalsFolder()], platform.OpenedFolders);
        Assert.Equal(before, Journals(world));
        Assert.DoesNotContain(shell.Rows.AllRows, row => row.RestoreLocked);
    }
}
