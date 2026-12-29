using System.Globalization;
using System.Text.Json;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-05, T-07-26, T-07-28: the first backup asks where backups should go, checks the folder live against every save folder, stores
/// the answer through the catalog writer and then backs up. No volume or drive type refuses or redirects a folder; only an overlap with
/// a save folder does (CAT-03).
/// </summary>
public sealed class BackupFolderChooserTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, System.Text.CompositeFormat.Parse(template), arguments);

    private static BackupFolderChooser ChooserOver(IShellEngine engine, IShellPlatform platform, IShellDialogs? dialogs = null, IUiDispatcher? ui = null) =>
        new(engine, platform, dialogs ?? new FakeDialogs(), ui ?? new InlineDispatcher());

    [Theory]
    [InlineData(@"E:\SaveBackups", "E:/SaveBackups")]
    [InlineData("  E:/Games/Saves  ", "E:/Games/Saves")]
    [InlineData(@"D:\a\b\c", "D:/a/b/c")]
    [Trait("Behavior", "BHV-UI-154")]
    public void The_stored_text_is_the_folder_with_forward_slashes(string typed, string stored)
    {
        Assert.Equal(stored, BackupFolderChooser.ToStoredText(typed));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-154")]
    public async Task A_usable_folder_is_described_by_its_drive_and_free_space_and_nothing_else()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest")) { Free = 1_209_462_790_554L };
        var platform = new FakePlatform { Drive = new DriveFacts("E:", DriveKind.Removable) };
        BackupFolderChooser chooser = ChooserOver(engine, platform);

        FolderCheck check = await chooser.CheckAsync(engine.Catalog, @"E:\SaveBackups", Ct);

        Assert.Equal(FolderCheckKind.Usable, check.Kind);
        string size = SizeFormat.Describe(1_209_462_790_554L, CultureInfo.CurrentCulture);
        Assert.Equal($"E: · {Strings.Drive_Removable} · {Fmt(Strings.FolderChoice_Free, size)}", check.Text);
    }

    [Theory]
    [InlineData("Fixed", "Drive_Fixed")]
    [InlineData("Network", "Drive_Network")]
    [InlineData("Unknown", "")]
    [Trait("Behavior", "BHV-UI-154")]
    public async Task The_drive_kind_is_a_word_in_the_status_line_and_a_kind_without_a_word_leaves_it_out(string kindName, string key)
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest")) { Free = null };
        var platform = new FakePlatform { Drive = new DriveFacts("D:", Enum.Parse<DriveKind>(kindName)) };
        BackupFolderChooser chooser = ChooserOver(engine, platform);

        FolderCheck check = await chooser.CheckAsync(engine.Catalog, "D:/Backups", Ct);

        Assert.Equal(FolderCheckKind.Usable, check.Kind);
        string word = key.Length == 0 ? string.Empty : Strings.ResourceManager.GetString(key, Strings.Culture)!;
        Assert.Equal(key.Length == 0 ? "D:" : $"D: · {word}", check.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-154")]
    public async Task A_folder_on_the_same_drive_as_the_saves_is_accepted_without_a_remark()
    {
        // The fake saves live on C:; the folder is on C: too. Only the drive line shows, as for any other folder.
        var engine = new FakeEngine(("alpha", "Alpha Quest")) { Free = 5L * 1024 * 1024 * 1024 };
        var platform = new FakePlatform { Drive = new DriveFacts("C:", DriveKind.Fixed) };
        BackupFolderChooser chooser = ChooserOver(engine, platform);

        FolderCheck check = await chooser.CheckAsync(engine.Catalog, "C:/Backups", Ct);

        Assert.Equal(FolderCheckKind.Usable, check.Kind);
        Assert.Equal($"C: · {Strings.Drive_Fixed} · {Fmt(Strings.FolderChoice_Free, SizeFormat.Describe(5L * 1024 * 1024 * 1024, CultureInfo.CurrentCulture))}", check.Text);
    }

    [Theory]
    [InlineData(OverlapRelation.SaveFolderContainsBackup, "FolderChoice_OverlapInside")]
    [InlineData(OverlapRelation.SaveFolderInsideBackup, "FolderChoice_OverlapContains")]
    [Trait("Behavior", "BHV-UI-155")]
    public async Task A_folder_that_overlaps_a_save_folder_is_refused_and_the_text_names_the_folder_and_the_game(OverlapRelation relation, string key)
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            Probe = text => new FolderProbe(text, new FolderOverlap("Alpha Quest", relation)),
        };
        BackupFolderChooser chooser = ChooserOver(engine, new FakePlatform());

        FolderCheck check = await chooser.CheckAsync(engine.Catalog, @"  C:\Saves  ", Ct);

        Assert.Equal(FolderCheckKind.Overlap, check.Kind);
        string template = Strings.ResourceManager.GetString(key, Strings.Culture)!;
        Assert.Equal(Fmt(template, @"C:\Saves", "Alpha Quest"), check.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-155")]
    public async Task Text_that_is_no_folder_path_an_empty_field_and_a_failing_check_each_have_their_own_answer()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest")) { Probe = _ => new FolderProbe(null, null) };
        BackupFolderChooser chooser = ChooserOver(engine, new FakePlatform());

        FolderCheck invalid = await chooser.CheckAsync(engine.Catalog, "???", Ct);
        FolderCheck empty = await chooser.CheckAsync(engine.Catalog, "   ", Ct);
        engine.Probe = _ => throw new IOException("share is gone");
        FolderCheck failed = await chooser.CheckAsync(engine.Catalog, "Z:/x", Ct);

        Assert.Equal(new FolderCheck(FolderCheckKind.Invalid, Strings.FolderChoice_Invalid), invalid);
        Assert.Equal(new FolderCheck(FolderCheckKind.None, string.Empty), empty);
        Assert.Equal(new FolderCheck(FolderCheckKind.CannotCheck, Strings.FolderChoice_CannotCheck), failed);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-155")]
    public async Task On_the_real_engine_a_folder_holding_a_save_folder_or_lying_in_one_is_an_overlap_and_a_sibling_is_not()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        var engine = new ShellEngine(world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(world.CatalogPath, Ct);
        BackupFolderChooser chooser = ChooserOver(engine, new FakePlatform());
        string saves = Path.Combine(world.Root, "saves");

        FolderCheck holds = await chooser.CheckAsync(load, saves, Ct);
        FolderCheck inside = await chooser.CheckAsync(load, Path.Combine(world.SaveFolder("alpha"), "backups"), Ct);
        FolderCheck same = await chooser.CheckAsync(load, world.SaveFolder("alpha"), Ct);
        FolderCheck sibling = await chooser.CheckAsync(load, Path.Combine(world.Root, "other backups"), Ct);
        FolderCheck relative = await chooser.CheckAsync(load, "my backups", Ct);

        Assert.Equal(FolderCheckKind.Overlap, holds.Kind);
        Assert.Equal(FolderCheckKind.Overlap, inside.Kind);
        Assert.Equal(FolderCheckKind.Overlap, same.Kind);
        Assert.Contains("Alpha Quest", holds.Text, StringComparison.Ordinal);
        Assert.Equal(FolderCheckKind.Usable, sibling.Kind);
        Assert.Equal(FolderCheckKind.Usable, relative.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-155")]
    public async Task The_status_line_follows_the_live_check_and_Use_this_folder_is_on_only_for_a_usable_folder()
    {
        FolderCheck[] answers =
        [
            new(FolderCheckKind.Usable, "E: · USB drive"),
            new(FolderCheckKind.Overlap, "E:/Saves is inside the save folder of Alpha Quest"),
            new(FolderCheckKind.Invalid, "not a path"),
            new(FolderCheckKind.None, string.Empty),
        ];
        var vm = new FolderChoiceViewModel((text, _) => Task.FromResult(answers[text.Length - 1]), _ => Task.FromResult<string?>(null), new InlineDispatcher());
        Assert.False(vm.UseState.IsEnabled);
        Assert.Null(vm.StatusText);

        vm.Folder = "a";
        await vm.Settled;
        Assert.True(vm.UseState.IsEnabled);
        Assert.Equal("E: · USB drive", vm.StatusText);
        Assert.Equal(BandTone.Ok, vm.StatusTone);

        vm.Folder = "ab";
        await vm.Settled;
        Assert.False(vm.UseState.IsEnabled);
        Assert.Equal(BandTone.Bad, vm.StatusTone);
        Assert.Contains("Alpha Quest", vm.StatusText, StringComparison.Ordinal);

        vm.Folder = "abc";
        await vm.Settled;
        Assert.False(vm.UseState.IsEnabled);
        Assert.Equal(BandTone.Bad, vm.StatusTone);

        vm.Folder = "abcd";
        await vm.Settled;
        Assert.False(vm.UseState.IsEnabled);
        Assert.Null(vm.StatusText);

        vm.Folder = string.Empty;
        Assert.False(vm.UseState.IsEnabled);
        Assert.Null(vm.StatusText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-155")]
    public async Task The_live_check_runs_off_the_thread_that_typed_and_an_answer_for_older_text_is_dropped()
    {
        var firstHeld = new TaskCompletionSource<FolderCheck>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Thread? typedOn = null;
        Thread? checkedOn = null;
        var vm = new FolderChoiceViewModel(
            async (text, _) =>
            {
                checkedOn ??= Thread.CurrentThread;
                if (text == "old")
                {
                    firstEntered.SetResult();
                    return await firstHeld.Task;
                }

                return new FolderCheck(FolderCheckKind.Usable, "new answer");
            },
            _ => Task.FromResult<string?>(null),
            new InlineDispatcher());

        var typer = new Thread(() =>
        {
            typedOn = Thread.CurrentThread;
            vm.Folder = "old";
        });
        typer.Start();
        typer.Join();
        await firstEntered.Task.WaitAsync(Timeout, Ct);
        Assert.NotSame(typedOn, checkedOn);

        vm.Folder = "newer";
        await vm.Settled.WaitAsync(Timeout, Ct);
        Assert.Equal("new answer", vm.StatusText);

        // The answer for the text that is no longer there arrives late and changes nothing.
        firstHeld.SetResult(new FolderCheck(FolderCheckKind.Overlap, "stale answer"));
        await Task.Delay(50, Ct);
        Assert.Equal("new answer", vm.StatusText);
        Assert.True(vm.UseState.IsEnabled);
        Assert.Equal(BandTone.Ok, vm.StatusTone);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-154")]
    public async Task Browse_puts_the_picked_folder_in_the_field_and_a_cancelled_picker_leaves_the_text()
    {
        string? start = "unset";
        string? answer = @"F:\Backups";
        var vm = new FolderChoiceViewModel(
            (_, _) => Task.FromResult(new FolderCheck(FolderCheckKind.Usable, "ok")),
            current =>
            {
                start = current;
                return Task.FromResult<string?>(answer);
            },
            new InlineDispatcher());
        vm.Folder = "typed";

        await vm.BrowseCommand.ExecuteAsync(null);
        Assert.Equal(@"F:\Backups", vm.Folder);
        Assert.Equal("typed", start);

        answer = null;
        await vm.BrowseCommand.ExecuteAsync(null);
        Assert.Equal(@"F:\Backups", vm.Folder);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-323")]
    public async Task Browse_stays_on_while_the_picker_is_open()
    {
        var answer = new TaskCompletionSource<string?>();
        var vm = new FolderChoiceViewModel(
            (_, _) => Task.FromResult(new FolderCheck(FolderCheckKind.Usable, "ok")),
            _ => answer.Task,
            new InlineDispatcher());

        Task browsing = vm.BrowseCommand.ExecuteAsync(null);
        Assert.True(vm.BrowseCommand.CanExecute(null));

        answer.SetResult(null);
        await browsing;
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-329")]
    public async Task Browse_for_the_backup_folder_starts_on_the_suggested_drive()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        var platform = new FakePlatform { SuggestedStart = "E:/" };
        var dialogs = new FakeDialogs
        {
            WhileOpen = (request, _) => ((FolderChoiceViewModel)request.Content!).BrowseCommand.ExecuteAsync(null),
            Answer = request => request.DismissId,
        };

        await ChooserOver(engine, platform, dialogs).ChooseAsync(engine.Catalog, Ct);

        Assert.Equal(["E:/"], platform.PickerStarts);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-154")]
    public async Task The_first_backup_dialog_has_the_texts_of_the_spec_and_gives_the_stored_text_for_Use_this_folder()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        var dialogs = new FakeDialogs();
        DialogRequest? seen = null;
        dialogs.Answer = request =>
        {
            seen = request;
            var content = (FolderChoiceViewModel)request.Content!;
            content.Folder = @"E:\SaveBackups";
            content.Settled.GetAwaiter().GetResult();
            return "use";
        };
        BackupFolderChooser chooser = ChooserOver(engine, new FakePlatform(), dialogs);

        string? stored = await chooser.ChooseAsync(engine.Catalog, Ct);

        Assert.Equal("E:/SaveBackups", stored);
        Assert.NotNull(seen);
        Assert.Equal(Strings.FolderChoice_Title, seen.Title);
        Assert.Equal(DialogSeverity.Info, seen.Severity);
        Assert.Equal([Strings.FolderChoice_Body], seen.Body);
        Assert.Equal([Strings.FolderChoice_Use, Strings.Shell_Cancel], seen.Buttons.Select(button => button.Text));
        DialogButton use = seen.Buttons[0];
        Assert.True(use.IsDefault);
        Assert.Same(((FolderChoiceViewModel)seen.Content!).UseState, use.State);
        Assert.True(seen.Buttons[1].IsDismiss);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-154")]
    public async Task Cancel_and_a_press_of_a_Use_button_that_is_off_both_give_no_folder()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        var dialogs = new FakeDialogs { Answer = request => request.DismissId };
        BackupFolderChooser chooser = ChooserOver(engine, new FakePlatform(), dialogs);

        Assert.Null(await chooser.ChooseAsync(engine.Catalog, Ct));

        // Enter on a default button that is off must not store an empty folder.
        dialogs.Answer = request => "use";
        Assert.Null(await chooser.ChooseAsync(engine.Catalog, Ct));
    }

    // ---- an empty games list, over the real engine on a temp folder

    [Fact]
    [Trait("Behavior", "BHV-UI-252")]
    public async Task With_no_games_the_status_bar_still_names_the_backup_folder_of_the_list()
    {
        using var rig = new Rig(AppWorld.Create());
        await rig.Shell.LoadAsync(Ct);

        await rig.UntilAsync(() => rig.Shell.StatusBar.FolderText.Contains(Path.GetFileName(rig.World.BackupRoot), StringComparison.Ordinal));
        Assert.NotEqual(Strings.StatusBar_NotChosen, rig.Shell.StatusBar.FolderText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-252")]
    public async Task With_no_games_a_changed_backup_folder_shows_in_the_status_bar()
    {
        using var rig = new Rig(AppWorld.Create());
        await rig.Shell.LoadAsync(Ct);
        await rig.UntilAsync(() => rig.Engine.Queue.Current.Phase == QueuePhase.Idle);
        string chosen = Path.Combine(rig.World.Root, "new backups");
        Directory.CreateDirectory(chosen);
        rig.ChooseFolder(chosen);

        rig.Shell.ChooseBackupFolderCommand.Execute(null);

        await rig.UntilAsync(() => rig.Shell.StatusBar.FolderText.Contains("new backups", StringComparison.Ordinal));
        using JsonDocument catalog = JsonDocument.Parse(rig.CatalogText);
        Assert.Equal(chosen.Replace('\\', '/'), catalog.RootElement.GetProperty("backupRoot").GetString());
    }

    // ---- the first backup of the window, over the real engine on a temp folder

    [Fact]
    [Trait("Behavior", "BHV-UI-154")]
    public async Task The_first_backup_asks_for_a_folder_stores_it_with_forward_slashes_and_then_backs_up_and_checks_the_other_rows_again()
    {
        using var rig = await Rig.OpenAsync(AppWorld.CreateWithoutBackupFolder(("alpha", "Alpha Quest"), ("beta", "Beta Run")));
        string chosen = Path.Combine(rig.World.Root, "my backups");
        rig.ChooseFolder(chosen);

        await rig.BackUpFirstRowAsync();
        await rig.UntilAsync(() => rig.Shell.Snackbar.IsVisible && rig.Shell.Snackbar.Text.StartsWith("Backed up", StringComparison.Ordinal));

        Assert.Equal(Strings.FolderChoice_Title, Assert.Single(rig.Dialogs.Requests).Title);
        using JsonDocument catalog = JsonDocument.Parse(rig.CatalogText);
        Assert.Equal(chosen.Replace('\\', '/'), catalog.RootElement.GetProperty("backupRoot").GetString());
        Assert.Single(Directory.GetFiles(Path.Combine(chosen, "alpha"), "*.zip"));
        Assert.Equal(2, catalog.RootElement.GetProperty("games").GetArrayLength());
        Assert.Equal(Strings.RelativeTime_JustNow, rig.Shell.Rows.Rows.First(row => row.Id.Value == "alpha").ListText);

        // The other rows were checked again against the new folder: the status bar names it now.
        await rig.UntilAsync(() => rig.Shell.StatusBar.FolderText.Contains("my backups", StringComparison.Ordinal));
        Assert.False(rig.Shell.StatusBar.IsDriveMissing);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-154")]
    public async Task Cancelling_the_first_backup_dialog_changes_no_file_starts_no_backup_and_says_so()
    {
        using var rig = await Rig.OpenAsync(AppWorld.CreateWithoutBackupFolder(("alpha", "Alpha Quest")));
        byte[] before = await File.ReadAllBytesAsync(rig.World.CatalogPath, Ct);
        rig.Dialogs.Answer = request => request.DismissId;

        await rig.BackUpFirstRowAsync();
        await rig.UntilAsync(() => rig.Shell.Snackbar.IsVisible);

        Assert.Equal(Strings.Backup_NoFolderCancelled, rig.Shell.Snackbar.Text);
        Assert.Equal(before, await File.ReadAllBytesAsync(rig.World.CatalogPath, Ct));
        Assert.False(File.Exists(rig.World.CatalogPath + ".bak"));
        Assert.False(Directory.Exists(rig.World.BackupRoot));
        Assert.Single(rig.Dialogs.Requests);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-155")]
    public async Task A_folder_that_holds_a_save_folder_cannot_be_used_in_the_dialog_and_nothing_is_written()
    {
        using var rig = await Rig.OpenAsync(AppWorld.CreateWithoutBackupFolder(("alpha", "Alpha Quest")));
        byte[] before = await File.ReadAllBytesAsync(rig.World.CatalogPath, Ct);
        string? status = null;
        bool useOn = true;
        rig.ChooseFolder(
            Path.Combine(rig.World.Root, "saves"),
            () =>
            {
                var content = (FolderChoiceViewModel)rig.Dialogs.Requests[^1].Content!;
                status = content.StatusText;
                useOn = content.UseState.IsEnabled;
            });

        await rig.BackUpFirstRowAsync();
        await rig.UntilAsync(() => rig.Shell.Snackbar.IsVisible);

        Assert.False(useOn);
        Assert.Contains("Alpha Quest", status, StringComparison.Ordinal);
        Assert.Contains(Path.Combine(rig.World.Root, "saves"), status, StringComparison.Ordinal);
        Assert.Equal(Strings.Backup_NoFolderCancelled, rig.Shell.Snackbar.Text);
        Assert.Equal(before, await File.ReadAllBytesAsync(rig.World.CatalogPath, Ct));
        Assert.Single(rig.Dialogs.Requests);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-156")]
    public async Task A_games_list_changed_while_the_dialog_was_open_names_the_act_shows_the_new_list_and_runs_no_backup()
    {
        using var rig = await Rig.OpenAsync(AppWorld.CreateWithoutBackupFolder(("alpha", "Alpha Quest")));
        string chosen = Path.Combine(rig.World.Root, "my backups");
        string outside = string.Empty;
        rig.ChooseFolder(
            chosen,
            () =>
            {
                outside = File.ReadAllText(rig.World.CatalogPath).Replace("Alpha Quest", "Alpha Quest II", StringComparison.Ordinal);
                File.WriteAllText(rig.World.CatalogPath, outside);
            });

        await rig.BackUpFirstRowAsync();
        await rig.UntilAsync(() => rig.Dialogs.Requests.Count == 2);

        DialogRequest refusal = rig.Dialogs.Requests[1];
        Assert.Equal(Strings.Dialog_ChangedOutside_Title, refusal.Title);
        Assert.EndsWith("Please choose the backup folder again.", Assert.Single(refusal.Body), StringComparison.Ordinal);
        Assert.Equal(outside, rig.CatalogText);
        Assert.False(Directory.Exists(chosen));
        await rig.UntilAsync(() => rig.Shell.Rows.Rows.Any(row => row.Name == "Alpha Quest II"));
        Assert.False(rig.Shell.Snackbar.IsVisible);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-157")]
    public async Task A_games_list_with_damaged_entries_is_not_written_and_no_backup_runs()
    {
        using AppWorld world = AppWorld.CreateWithoutBackupFolder(("alpha", "Alpha Quest"));
        string save = world.SaveFolder("alpha").Replace('\\', '/');
        await File.WriteAllTextAsync(
            world.CatalogPath,
            $$"""
            {
              "games": [
                { "id": "alpha", "displayName": "Alpha Quest", "saveDirTemplate": "{{save}}" },
                { "id": "broken", "displayName": "Broken" }
              ]
            }
            """,
            Ct);
        byte[] before = await File.ReadAllBytesAsync(world.CatalogPath, Ct);
        using var rig = await Rig.OpenAsync(world);
        string chosen = Path.Combine(world.Root, "my backups");
        rig.ChooseFolder(chosen);

        await rig.BackUpFirstRowAsync();
        await rig.UntilAsync(() => rig.Dialogs.Requests.Count == 2);

        Assert.Equal(Strings.Dialog_DamagedEntries_Title, rig.Dialogs.Requests[1].Title);
        Assert.Contains(Fmt(Strings.CatalogDamagedLine, 4), Assert.Single(rig.Dialogs.Requests[1].Body), StringComparison.Ordinal);
        Assert.Equal(before, await File.ReadAllBytesAsync(world.CatalogPath, Ct));
        Assert.False(Directory.Exists(chosen));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-154")]
    public async Task The_fix_of_a_backup_folder_failure_opens_the_same_dialog_and_stores_the_new_folder()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            BackUpResult = _ => EnsureBackupResult.Failed(OperationError.Of(ErrorCode.BackupRootUnavailable, "C:/fake/backups")),
        };
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        using ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", new FakePlatform(), gate, dialogs);
        await shell.LoadAsync(Ct);
        ui.RunPending();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        dialogs.Answer = request =>
        {
            if (request.Content is FolderChoiceViewModel content)
            {
                content.Folder = @"E:\Backups";
                content.Settled.GetAwaiter().GetResult();
                ui.RunPending();
                return "use";
            }

            request.Buttons[0].Run!();
            return "fix";
        };

        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        shell.BackUpCommand.Execute(null);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        await shell.ResultTask.WaitAsync(Timeout, Ct);
        await shell.FlowTask.WaitAsync(Timeout, Ct);

        Assert.Equal([Strings.Result_Failed_Title.Replace("{0}", "Alpha Quest", StringComparison.Ordinal), Strings.FolderChoice_Title], dialogs.Requests.Select(request => request.Title));
        CatalogEdit edit = Assert.Single(engine.Saves);
        Assert.Equal(CatalogEditKind.ChangeBackupFolder, edit.Kind);
        Assert.Equal("E:/Backups", engine.Catalog.Data.BackupRootTemplate);
        Assert.Equal(1, engine.BackUpCalls);
    }

    private sealed class InlineDispatcher : IUiDispatcher
    {
        public void Post(Action action) => action();
    }

    private sealed class Rig : IDisposable
    {
        public Rig(AppWorld world)
        {
            World = world;
            Engine = new ShellEngine(world.Engine);
            Ui = new ManualDispatcher();
            Gate = new CommandGate();
            Dialogs = new FakeDialogs(Gate);
            Platform = new FakePlatform();
            Shell = ShellRig.Create(Engine, Ui, TimeProvider.System, world.CatalogPath, Platform, Gate, Dialogs);
        }

        public AppWorld World { get; }

        public ShellEngine Engine { get; }

        public ManualDispatcher Ui { get; }

        public CommandGate Gate { get; }

        public FakeDialogs Dialogs { get; }

        public FakePlatform Platform { get; }

        public ShellViewModel Shell { get; }

        public string CatalogText => File.ReadAllText(World.CatalogPath);

        public static async Task<Rig> OpenAsync(AppWorld world)
        {
            var rig = new Rig(world);
            await rig.Shell.LoadAsync(Ct);
            await rig.UntilAsync(() => rig.Shell.Rows.Rows.Count > 0 && rig.Engine.Queue.Current.Phase == QueuePhase.Idle);
            return rig;
        }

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
                await Task.Delay(10, Ct);
            }
        }

        public async Task BackUpFirstRowAsync()
        {
            Shell.Rows.SelectedRow = Shell.Rows.Rows[0];
            // The queue is idle one UI turn before the row has its state, so the command is waited for and not looked at once.
            await UntilAsync(() => Shell.BackUpCommand.CanExecute(null));
            Shell.BackUpCommand.Execute(null);
            await Shell.FlowTask.WaitAsync(Timeout, Ct);
            await UntilAsync(() => Engine.Queue.Current.Phase == QueuePhase.Idle);
        }

        // Answers the folder dialog by typing a folder, letting the live check finish and pressing Use this folder; other dialogs get their default.
        public void ChooseFolder(string folder, Action? beforeUse = null) =>
            Dialogs.Answer = request =>
            {
                if (request.Content is not FolderChoiceViewModel content)
                {
                    return request.DefaultId ?? request.DismissId;
                }

                content.Folder = folder;
                content.Settled.GetAwaiter().GetResult();
                Ui.RunPending();
                beforeUse?.Invoke();
                return content.UseState.IsEnabled ? "use" : "cancel";
            };

        public void Dispose()
        {
            Shell.Dispose();
            World.Dispose();
        }
    }
}
