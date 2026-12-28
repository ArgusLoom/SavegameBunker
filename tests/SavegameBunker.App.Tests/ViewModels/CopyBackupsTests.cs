using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-08, T-07-42 to T-07-44: the copy of the backups to a new folder. It is one queued Relocation operation over every game, with a
/// dialog that shows the progress and cancels it; the folder is switched only after the copy dialog is gone and only after a clean report
/// or an explicit choice. An archive of the old folder is never deleted, and a copy that was cancelled can be run again without losing
/// or rewriting one that was copied.
/// </summary>
public sealed class CopyBackupsTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static GameId Id(string id) => GameId.Create(id)!;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static string Count(long value) => SizeFormat.Count(value, CultureInfo.CurrentCulture);

    private static string Size(long bytes) => SizeFormat.Describe(bytes, CultureInfo.CurrentCulture);

    private static string BackupsText(int count) =>
        count == 1 ? Strings.RootChange_Backups_One : Fmt(Strings.RootChange_Backups_Many, Count(count));

    private static Result<RootComparison> Missing(int archives, int games, long bytes) =>
        Result.Ok(new RootComparison(BackupRootPresence.Available, archives, bytes, games, archives, bytes, []));

    private static FakeEngine TwoGames() =>
        new(("alpha", "Alpha Quest"), ("beta", "Beta Run")) { Compare = (_, _, _) => Missing(4, 2, 8_000_000_000) };

    private static OperationProgress Report(OperationId op, long bytes, int items) =>
        new(op, OperationPhase.Publishing, bytes, 8_000_000_000, false, items, 4);

    // The dialog of a copy stays open until its token is cancelled, as the real one does until the copy has ended.
    private static Task WhileCopying(DialogRequest request, CancellationToken token) =>
        request.Content is CopyProgressViewModel ? Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, token) : Task.CompletedTask;

    private static CopyProgressViewModel CopyContent(EngineRig rig) =>
        Assert.IsType<CopyProgressViewModel>(rig.Dialogs.Requests.Single(request => request.Content is CopyProgressViewModel).Content);

    // ---- the copy and its dialog

    [Fact]
    [Trait("Behavior", "BHV-UI-209")]
    public async Task The_copy_is_one_Relocation_operation_over_every_game_shows_its_progress_and_switches_after_its_dialog_is_gone()
    {
        FakeEngine engine = TwoGames();
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        OperationKind? kind = null;
        IReadOnlyList<GameId>? asked = null;
        engine.Relocate = async (games, progress, op, token) =>
        {
            kind = engine.Queue.Current.Kind;
            asked = games;
            progress!.Report(Report(op, 1_600_000_000, 1));
            running.SetResult();
            await release.Task.WaitAsync(token);
            return Result.Ok(new RelocationReport([new GameRelocation(Id("alpha"), 2, 0, []), new GameRelocation(Id("beta"), 1, 1, [])]));
        };
        using EngineRig rig = new(engine);
        bool dialogOpenAtSave = true;
        engine.BeforeSave = () => dialogOpenAtSave = rig.Gate.IsDialogOpen;
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", "copy");
        rig.Dialogs.WhileOpen = WhileCopying;

        rig.Shell.ChooseBackupFolderCommand.Execute(null);
        await running.Task.WaitAsync(Timeout, Ct);
        await rig.UntilAsync(() => rig.Dialogs.Requests.Any(request => request.Content is CopyProgressViewModel));
        CopyProgressViewModel content = CopyContent(rig);
        await rig.UntilAsync(() => content.IsKnown);

        DialogRequest copying = rig.Dialogs.Requests[^1];
        Assert.Equal(Fmt(Strings.RootChange_Copying_Title, "F:/GameBackups"), copying.Title);
        Assert.Equal([Strings.Shell_Cancel], copying.Buttons.Select(button => button.Text));
        Assert.Equal(Fmt(Strings.RootChange_Copying_Note, "C:/fake/backups"), content.Note);
        Assert.Equal(Fmt(Strings.RootChange_Copying_Items, Count(1), Count(4)) + " \u00B7 " + Fmt(Strings.Progress_Of, Size(1_600_000_000), Size(8_000_000_000)), content.Line);
        Assert.Equal(20, content.Percent);
        Assert.Equal(OperationKind.Relocation, kind);
        Assert.Equal([Id("alpha"), Id("beta")], asked);

        // Every other command is off while the copy runs; only Cancel is on.
        Assert.False(rig.Shell.BackUpCommand.CanExecute(null));
        Assert.False(rig.Shell.RefreshCommand.CanExecute(null));
        Assert.False(rig.Shell.ChooseBackupFolderCommand.CanExecute(null));
        Assert.False(rig.Shell.ChangeSaveFolderCommand.CanExecute(rig.Shell.Rows.Rows.First()));
        Assert.False(rig.Shell.RestoreCommand.CanExecute(null));
        Assert.True(rig.Gate.CanCancel);
        Assert.Empty(engine.Saves);

        release.SetResult();
        await rig.Shell.FlowTask.WaitAsync(Timeout, Ct);
        rig.Ui.RunPending();

        Assert.False(dialogOpenAtSave);
        Assert.Equal(CatalogEditKind.ChangeBackupFolder, Assert.Single(engine.Saves).Kind);
        Assert.Equal("F:/GameBackups", engine.Catalog.Data.BackupRootTemplate);
        Assert.Equal(Fmt(Strings.RootChange_Copied, BackupsText(4), "F:/GameBackups", "C:/fake/backups"), rig.Shell.Snackbar.Text);
        Assert.Equal(["relocate", "save"], engine.Events.Where(name => name is "relocate" or "save").ToArray());
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-209")]
    public async Task The_switch_after_a_copy_does_not_wait_for_the_check_of_the_games_that_the_copy_interrupted()
    {
        FakeEngine engine = TwoGames();
        using EngineRig rig = new(engine);
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", "copy");
        Func<DialogRequest, string> answer = rig.Dialogs.Answer!;

        // The check of the games stops at beta each time it runs, so it is still running when the comparison and the copy start.
        FakeEngine.Gate held = engine.HoldCheck("beta");
        rig.Dialogs.Answer = request =>
        {
            if (request.Content is CopyOfferViewModel)
            {
                Assert.True(held.Entered.Task.Wait(Timeout, Ct));
            }

            return answer(request);
        };
        Func<string, string, IReadOnlyList<GameId>, Result<RootComparison>> compare = engine.Compare!;
        engine.Compare = (from, to, games) =>
        {
            held = engine.HoldCheck("beta");
            return compare(from, to, games);
        };
        engine.Relocate = (games, _, _, _) =>
        {
            engine.HoldCheck("beta");
            return Task.FromResult(Result.Ok(new RelocationReport([.. games.Select(game => new GameRelocation(game, 1, 0, []))])));
        };
        rig.Shell.RefreshCommand.Execute(null);
        await held.Entered.Task.WaitAsync(Timeout, Ct);

        await rig.ChooseAsync();

        Assert.Equal("F:/GameBackups", engine.Catalog.Data.BackupRootTemplate);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-209")]
    public async Task Cancel_in_the_copy_dialog_cancels_the_operation_changes_no_list_and_says_what_stays()
    {
        FakeEngine engine = TwoGames();
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.Relocate = async (_, progress, op, token) =>
        {
            progress!.Report(Report(op, 1_600_000_000, 1));
            running.SetResult();
            try
            {
                await Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, token);
            }
            catch (OperationCanceledException)
            {
                // The copy stops where it is, as the engine does, and reports that it was cancelled.
            }

            return Result.Cancelled<RelocationReport>();
        };
        using EngineRig rig = new(engine);
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", "copy");

        // The player presses Cancel once the copy has started: the dialog's answer is its dismiss button.
        rig.Dialogs.WhileOpen = async (request, token) =>
        {
            if (request.Content is CopyProgressViewModel)
            {
                await running.Task.WaitAsync(token);
            }
        };

        await rig.ChooseAsync();

        Assert.Empty(engine.Saves);
        Assert.Equal("C:/fake/backups", engine.Catalog.Data.BackupRootTemplate);
        Assert.Equal(Fmt(Strings.RootChange_CopyCancelled, "C:/fake/backups", "F:/GameBackups"), rig.Shell.Snackbar.Text);
        Assert.Equal(QueuePhase.Idle, engine.Queue.Current.Phase);
        Assert.Single(engine.Relocations);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-209")]
    public async Task A_copy_that_cannot_start_names_the_reason_and_changes_nothing()
    {
        FakeEngine engine = TwoGames();
        engine.Relocate = (_, _, _, _) => Task.FromResult(Result.Fail<RelocationReport>(OperationError.Of(ErrorCode.BackupRootUnavailable, "F:/GameBackups")));
        using EngineRig rig = new(engine);
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", "copy");
        rig.Dialogs.WhileOpen = WhileCopying;

        await rig.ChooseAsync();

        DialogRequest refusal = rig.Dialogs.Requests[^1];
        Assert.Equal(Strings.RootChange_Refused_Title, refusal.Title);
        Assert.Equal(Messages.Describe(OperationError.Of(ErrorCode.BackupRootUnavailable, "F:/GameBackups")), Assert.Single(refusal.Body));
        Assert.Empty(engine.Saves);
    }

    // ---- what a copy that left something behind says

    private static RelocationReport WithProblems(out OperationError first, out OperationError second)
    {
        first = OperationError.Of(ErrorCode.RelocationConflict, "F:/GameBackups/alpha/2026-12-01_10-00-00.zip");
        second = OperationError.Of(ErrorCode.WriteFailed, "F:/GameBackups/beta");
        return new RelocationReport([new GameRelocation(Id("alpha"), 2, 0, [first]), new GameRelocation(Id("beta"), 0, 1, [second])]);
    }

    [Theory]
    [InlineData("keep")]
    [InlineData("use")]
    [Trait("Behavior", "BHV-UI-210")]
    public async Task A_copy_that_left_backups_behind_lists_each_with_its_reason_and_Keep_current_folder_is_the_default(string answer)
    {
        FakeEngine engine = TwoGames();
        RelocationReport report = WithProblems(out OperationError first, out OperationError second);
        engine.Relocate = (_, _, _, _) => Task.FromResult(Result.Ok(report));
        using EngineRig rig = new(engine);
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", "copy");
        rig.Dialogs.WhileOpen = WhileCopying;
        Func<DialogRequest, string> script = rig.Dialogs.Answer!;
        rig.Dialogs.Answer = request => request.Title == Strings.RootChange_Problems_Title ? answer : script(request);

        await rig.ChooseAsync();

        DialogRequest problems = rig.Dialogs.Requests[^1];
        Assert.Equal(Strings.RootChange_Problems_Title, problems.Title);
        Assert.Equal([Fmt(Strings.RootChange_Problems_Counts, Count(3), Count(2))], problems.Body);
        Assert.Equal([Messages.Describe(first), Messages.Describe(second)], problems.Entries);
        Assert.Equal(Fmt(Strings.RootChange_Problems_Note, "C:/fake/backups"), problems.Note);
        Assert.Equal([Strings.RootChange_Problems_Use, Strings.RootChange_Problems_Keep], problems.Buttons.Select(button => button.Text));
        Assert.False(problems.Buttons[0].IsDefault);
        Assert.True(problems.Buttons[1].IsDefault);
        Assert.True(problems.Buttons[1].IsDismiss);
        if (answer == "use")
        {
            Assert.Equal(CatalogEditKind.ChangeBackupFolder, Assert.Single(engine.Saves).Kind);
            Assert.Equal(Fmt(Strings.RootChange_Switched, "F:/GameBackups"), rig.Shell.Snackbar.Text);
        }
        else
        {
            Assert.Empty(engine.Saves);
            Assert.Equal("C:/fake/backups", engine.Catalog.Data.BackupRootTemplate);
            Assert.Equal(Fmt(Strings.RootChange_Problems_Kept, "C:/fake/backups"), rig.Shell.Snackbar.Text);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-210")]
    public async Task A_switch_the_writer_refuses_after_a_clean_copy_is_explained_and_says_nothing_of_a_success()
    {
        FakeEngine engine = TwoGames();
        engine.Relocate = (games, _, _, _) => Task.FromResult(Result.Ok(new RelocationReport([.. games.Select(game => new GameRelocation(game, 2, 0, []))])));
        engine.SaveResult = (_, edit) => CatalogSaveResult.Refused(OperationError.Of(ErrorCode.CatalogChangedExternally, "games.json"), edit);
        using EngineRig rig = new(engine);
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", "copy");
        rig.Dialogs.WhileOpen = WhileCopying;

        await rig.ChooseAsync();

        Assert.Equal(Strings.Dialog_ChangedOutside_Title, rig.Dialogs.Requests[^1].Title);
        Assert.False(rig.Shell.Snackbar.IsVisible);
        Assert.Single(engine.Relocations);
    }

    // ---- closing the window during the copy

    [Fact]
    [Trait("Behavior", "BHV-UI-211")]
    public async Task Closing_during_the_copy_asks_with_both_folders_the_copy_dialog_steps_aside_and_comes_back_and_Cancel_and_close_ends_the_copy()
    {
        FakeEngine engine = TwoGames();
        var running = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.Relocate = async (_, progress, op, token) =>
        {
            progress!.Report(Report(op, 1_600_000_000, 1));
            running.TrySetResult();
            try
            {
                await Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, token);
            }
            catch (OperationCanceledException)
            {
                // Stops where it is.
            }

            return Result.Cancelled<RelocationReport>();
        };
        var gate = new CommandGate();
        var ui = new ManualDispatcher();
        using var dialogs = new SerialDialogs(gate);
        using ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", new FakePlatform(), gate, dialogs);
        await shell.LoadAsync(Ct);
        await Until(ui, () => shell.Rows.Rows.Count > 0 && engine.Queue.Current.Phase == QueuePhase.Idle);
        string closeAnswer = CloseFlow.KeepWaitingId;
        dialogs.Script = async (request, token) =>
        {
            switch (request.Content)
            {
                case FolderChoiceViewModel choice:
                    choice.Folder = "F:/GameBackups";
                    await choice.Settled;
                    ui.RunPending();
                    return "use";
                case CopyOfferViewModel:
                    return "copy";
                case CopyProgressViewModel:
                    // Open until the flow or the host closes it; a close is the dismiss answer.
                    try
                    {
                        await Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, token);
                    }
                    catch (OperationCanceledException)
                    {
                        // Closed from outside.
                    }

                    return request.DismissId;
                default:
                    return request.Title == Strings.Close_Relocation_Title ? closeAnswer : request.DefaultId ?? request.DismissId;
            }
        };

        shell.ChooseBackupFolderCommand.Execute(null);
        await running.Task.WaitAsync(Timeout, Ct);
        await Until(ui, () => dialogs.OpenedTitles.Count(title => title == Fmt(Strings.RootChange_Copying_Title, "F:/GameBackups")) == 1);

        Task<bool> closing = shell.Closing.RunAsync();
        await Until(ui, () => dialogs.OpenedTitles.Contains(Strings.Close_Relocation_Title));
        DialogRequest question = dialogs.Requests.Single(request => request.Title == Strings.Close_Relocation_Title);
        Assert.Equal([Fmt(Strings.Close_Relocation_Body, "F:/GameBackups", "C:/fake/backups")], question.Body);

        // The player keeps the copy going: the window stays, and the copy dialog is there again.
        Assert.False(await closing.WaitAsync(Timeout, Ct));
        await Until(ui, () => dialogs.OpenedTitles.Count(title => title == Fmt(Strings.RootChange_Copying_Title, "F:/GameBackups")) == 2);
        Assert.Equal(QueuePhase.Running, engine.Queue.Current.Phase);

        // The player closes: the copy is cancelled, nothing is switched, and the window may close.
        closeAnswer = CloseFlow.CancelAndCloseId;
        Assert.True(await shell.Closing.RunAsync().WaitAsync(Timeout, Ct));
        await shell.FlowTask.WaitAsync(Timeout, Ct);
        Assert.Empty(engine.Saves);
        Assert.Equal(QueuePhase.Idle, engine.Queue.Current.Phase);
    }

    private static async Task Until(ManualDispatcher ui, Func<bool> condition)
    {
        DateTime stop = DateTime.UtcNow + Timeout;
        while (true)
        {
            ui.RunPending();
            if (condition())
            {
                return;
            }

            Assert.True(DateTime.UtcNow < stop, "The condition did not become true in time.");
            await Task.Delay(10, Ct);
        }
    }

    // ---- over the real engine, on real folders

    private static Dictionary<string, string> Fingerprint(string folder) =>
        !Directory.Exists(folder)
            ? []
            : Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .ToDictionary(path => Path.GetRelativePath(folder, path), path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) + ":" + new FileInfo(path).Length, StringComparer.OrdinalIgnoreCase);

    private static Func<DialogRequest, string> Typing(WorldRig rig, string folder, string offer) =>
        request =>
        {
            switch (request.Content)
            {
                case FolderChoiceViewModel choice:
                    choice.Folder = folder;
                    choice.Settled.GetAwaiter().GetResult();
                    rig.Ui.RunPending();
                    return choice.UseState.IsEnabled ? "use" : "cancel";
                case CopyOfferViewModel:
                    return offer;
                default:
                    return request.DefaultId ?? request.DismissId;
            }
        };

    private static async Task RunChooseAsync(WorldRig rig)
    {
        rig.Shell.ChooseBackupFolderCommand.Execute(null);
        await rig.Shell.FlowTask.WaitAsync(Timeout, Ct);
        await rig.UntilAsync(() => rig.Engine.Queue.Current.Phase == QueuePhase.Idle);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-212")]
    public async Task On_the_real_engine_the_copy_publishes_every_archive_byte_for_byte_leaves_the_old_folder_as_it_was_and_then_switches()
    {
        using WorldRig rig = await WorldRig.OpenAsync(AppWorld.Create(("alpha", "Alpha Quest"), ("beta", "Beta Run")));
        await rig.BackUpAllAsync();
        string oldRoot = rig.World.BackupRoot;
        string newRoot = Path.Combine(rig.World.Root, "newroot");
        Dictionary<string, string> before = Fingerprint(oldRoot);
        Assert.Equal(2, before.Count);
        rig.Dialogs.Answer = Typing(rig, newRoot, "copy");
        rig.Dialogs.WhileOpen = WhileCopying;

        await RunChooseAsync(rig);

        Assert.Equal(before, Fingerprint(oldRoot));
        Assert.Equal(before, Fingerprint(newRoot));
        Assert.Empty(Directory.GetFiles(newRoot, "*.tmp", SearchOption.AllDirectories));
        Assert.Contains("\"backupRoot\": \"" + newRoot.Replace('\\', '/') + "\"", await File.ReadAllTextAsync(rig.World.CatalogPath, Ct), StringComparison.Ordinal);
        await rig.UntilAsync(() => rig.Shell.Snackbar.Text == Fmt(Strings.RootChange_Copied, BackupsText(2), newRoot, oldRoot));
        await rig.UntilAsync(() => rig.Shell.Rows.Rows.All(row => row.State.Kind == GameStateKind.Current));
        Assert.Single(rig.Engine.ListArchives(newRoot, Id("alpha")).Archives);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-212")]
    public async Task On_the_real_engine_a_same_named_archive_with_other_bytes_is_reported_and_left_alone_and_the_folder_is_kept()
    {
        using WorldRig rig = await WorldRig.OpenAsync(AppWorld.Create(("alpha", "Alpha Quest"), ("beta", "Beta Run")));
        await rig.BackUpAllAsync();
        string oldRoot = rig.World.BackupRoot;
        string newRoot = Path.Combine(rig.World.Root, "newroot");
        string alphaName = Path.GetFileName(Directory.GetFiles(Path.Combine(oldRoot, "alpha")).Single());
        string clash = Path.Combine(newRoot, "alpha", alphaName);
        Directory.CreateDirectory(Path.GetDirectoryName(clash)!);
        await File.WriteAllTextAsync(clash, "someone else's bytes", Ct);
        Dictionary<string, string> oldBefore = Fingerprint(oldRoot);
        byte[] clashBefore = await File.ReadAllBytesAsync(clash, Ct);
        rig.Dialogs.Answer = Typing(rig, newRoot, "copy");
        rig.Dialogs.WhileOpen = WhileCopying;

        await RunChooseAsync(rig);

        DialogRequest problems = rig.Dialogs.Requests[^1];
        Assert.Equal(Strings.RootChange_Problems_Title, problems.Title);
        string entry = Assert.Single(problems.Entries!);
        Assert.Equal(Messages.Describe(OperationError.Of(ErrorCode.RelocationConflict, clash)), entry);
        Assert.Equal(clashBefore, await File.ReadAllBytesAsync(clash, Ct));
        Assert.Single(Directory.GetFiles(Path.Combine(newRoot, "beta"), "*.zip"));
        Assert.Equal(oldBefore, Fingerprint(oldRoot));
        Assert.DoesNotContain(newRoot.Replace('\\', '/'), await File.ReadAllTextAsync(rig.World.CatalogPath, Ct), StringComparison.Ordinal);
        await rig.UntilAsync(() => rig.Shell.Snackbar.Text == Fmt(Strings.RootChange_Problems_Kept, oldRoot));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-212")]
    public async Task On_the_real_engine_a_copy_cancelled_between_two_archives_keeps_what_it_copied_and_a_second_copy_finishes_without_losing_or_rewriting_one()
    {
        HoldingEngine? tap = null;
        using WorldRig rig = await WorldRig.OpenAsync(
            AppWorld.Create(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("gamma", "Gamma Ray")),
            inner => tap = new HoldingEngine(inner, _ => false));
        await rig.BackUpAllAsync();
        string oldRoot = rig.World.BackupRoot;
        string newRoot = Path.Combine(rig.World.Root, "newroot");
        Dictionary<string, string> oldBefore = Fingerprint(oldRoot);
        Assert.Equal(3, oldBefore.Count);
        bool cancelled = false;
        tap!.RelocationTap = progress =>
        {
            if (progress.ItemsDone >= 1 && !cancelled)
            {
                cancelled = true;
                rig.Engine.Queue.CancelCurrent();
            }
        };
        rig.Dialogs.Answer = Typing(rig, newRoot, "copy");
        rig.Dialogs.WhileOpen = WhileCopying;

        await RunChooseAsync(rig);

        Dictionary<string, string> partial = Fingerprint(newRoot);
        Assert.True(cancelled);
        Assert.InRange(partial.Count, 1, 2);
        Assert.All(partial, pair => Assert.Equal(oldBefore[pair.Key], pair.Value));
        Assert.Empty(Directory.GetFiles(newRoot, "*.tmp", SearchOption.AllDirectories));
        Assert.Equal(oldBefore, Fingerprint(oldRoot));
        Assert.DoesNotContain(newRoot.Replace('\\', '/'), await File.ReadAllTextAsync(rig.World.CatalogPath, Ct), StringComparison.Ordinal);
        await rig.UntilAsync(() => rig.Shell.Snackbar.Text == Fmt(Strings.RootChange_CopyCancelled, oldRoot, newRoot));
        Dictionary<string, DateTime> writtenBefore = Directory.GetFiles(newRoot, "*.zip", SearchOption.AllDirectories).ToDictionary(path => path, path => File.GetLastWriteTimeUtc(path));

        // The same copy again: nothing is lost, nothing that was copied is rewritten, and the folder switches after a clean report.
        tap.RelocationTap = null;
        await RunChooseAsync(rig);

        Assert.Equal(oldBefore, Fingerprint(newRoot));
        Assert.Equal(oldBefore, Fingerprint(oldRoot));
        Assert.All(writtenBefore, pair => Assert.Equal(pair.Value, File.GetLastWriteTimeUtc(pair.Key)));
        Assert.Contains("\"backupRoot\": \"" + newRoot.Replace('\\', '/') + "\"", await File.ReadAllTextAsync(rig.World.CatalogPath, Ct), StringComparison.Ordinal);
    }

    private sealed class SerialDialogs(CommandGate gate) : IShellDialogs, IDisposable
    {
        private readonly SemaphoreSlim _one = new(1, 1);
        private readonly List<DialogRequest> _requests = [];

        public Func<DialogRequest, CancellationToken, Task<string>>? Script { get; set; }

        public IReadOnlyList<DialogRequest> Requests
        {
            get
            {
                lock (_requests)
                {
                    return [.. _requests];
                }
            }
        }

        public void Dispose() => _one.Dispose();

        public IReadOnlyList<string> OpenedTitles => [.. Requests.Select(request => request.Title)];

        public async Task<string> ShowAsync(DialogRequest request, CancellationToken cancellationToken = default)
        {
            // One dialog at a time, as the real host does: a request waits for the one before it, and a token cancelled while it waits drops it.
            try
            {
                await _one.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return request.DismissId;
            }

            try
            {
                lock (_requests)
                {
                    _requests.Add(request);
                }

                gate.SetDialogOpen(true);
                return await Script!(request, cancellationToken);
            }
            finally
            {
                gate.SetDialogOpen(false);
                _one.Release();
            }
        }
    }
}
