using System.Globalization;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-13, T-08-22: the one call of the App that deletes a backup, over the real engine in a temp folder. It deletes only an archive
/// the listing of the game holds now; every other path is refused and the file stays on disk. Then the flow around that call over
/// <see cref="FakeEngine"/>: the question, the delete as an operation, and the refusal while a restore is unfinished (D-02).
/// </summary>
public sealed class DeleteBackupFlowTests : IDisposable
{
    private readonly AppWorld _world = AppWorld.Create(("alpha", "Alpha Quest"), ("beta", "Beta Saga"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static GameId Alpha => GameId.Create("alpha")!;

    public void Dispose() => _world.Dispose();

    // A file under the world's folder; a listing reads names and never opens an archive, so any content will do.
    private string Write(params string[] parts)
    {
        string path = Path.Combine([_world.Root, .. parts]);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "archive");
        return path;
    }

    private string[] EveryFile() => [.. Directory.EnumerateFiles(_world.Root, "*.*", SearchOption.AllDirectories).Where(path => path.EndsWith(".zip", StringComparison.Ordinal) || path.EndsWith(".txt", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];

    // The path as the listing spells it, which is what the restore picker hands back.
    private static string Listed(ShellEngine engine, CatalogLoad load, string fileName) =>
        engine.ListArchives(engine.ResolveBackupRoot(load).Value, Alpha).Archives.Single(archive => archive.FileName == fileName).FullPath;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-UI-287")]
    public async Task A_listed_archive_is_deleted_also_in_another_case_and_its_sibling_stays(bool otherCase)
    {
        string doomed = Write("backups", "alpha", "doomed.zip");
        string kept = Write("backups", "alpha", "kept.zip");
        var engine = new ShellEngine(_world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(_world.CatalogPath, Ct);
        string listed = Listed(engine, load, "doomed.zip");

        Result<string> result = await engine.DeleteArchiveAsync(load, Alpha, otherCase ? listed.ToUpperInvariant() : listed, Ct);

        Assert.True(result.IsSuccess);

        // The engine is given the path of the listing, not the caller's spelling of it.
        Assert.Equal(listed, result.Value);
        Assert.False(File.Exists(doomed));
        Assert.True(File.Exists(kept));
    }

    [Theory]
    [InlineData("another game")]
    [InlineData("up and into another game")]
    [InlineData("beside the backup folder")]
    [InlineData("beside the game folders")]
    [InlineData("below the game folder")]
    [InlineData("not a zip")]
    [InlineData("the game folder")]
    [InlineData("relative")]
    [InlineData("forward slashes")]
    [InlineData("blank")]
    [Trait("Behavior", "BHV-UI-287")]
    public async Task A_path_the_listing_of_the_game_does_not_hold_is_not_found_and_nothing_is_deleted(string which)
    {
        string mine = Write("backups", "alpha", "mine.zip");
        string theirs = Write("backups", "beta", "theirs.zip");
        string outside = Write("outside.zip");
        string loose = Write("backups", "loose.zip");
        string nested = Write("backups", "alpha", "old", "nested.zip");
        string note = Write("backups", "alpha", "note.txt");
        var engine = new ShellEngine(_world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(_world.CatalogPath, Ct);
        string listed = Listed(engine, load, "mine.zip");
        string folder = Path.GetDirectoryName(listed)!;
        string path = which switch
        {
            "another game" => theirs,
            "up and into another game" => Path.Combine(folder, "..", "beta", "theirs.zip"),
            "beside the backup folder" => outside,
            "beside the game folders" => loose,
            "below the game folder" => nested,
            "not a zip" => note,
            "the game folder" => folder,
            "relative" => Path.Combine("alpha", "mine.zip"),
            "forward slashes" => listed.Replace('\\', '/'),
            _ => " ",
        };
        string[] before = EveryFile();

        Result<string> result = await engine.DeleteArchiveAsync(load, Alpha, path, Ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ArchiveNotFound, result.Error!.Code);
        Assert.Equal(before, EveryFile());
        Assert.True(File.Exists(mine));
        Assert.True(File.Exists(theirs));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-287")]
    public async Task A_game_the_catalog_does_not_hold_keeps_its_archives()
    {
        string orphan = Write("backups", "gone", "orphan.zip");
        var engine = new ShellEngine(_world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(_world.CatalogPath, Ct);
        GameId gone = GameId.Create("gone")!;
        string listed = Assert.Single(engine.ListArchives(engine.ResolveBackupRoot(load).Value, gone).Archives).FullPath;

        Result<string> result = await engine.DeleteArchiveAsync(load, gone, listed, Ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ArchiveNotFound, result.Error!.Code);
        Assert.True(File.Exists(orphan));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-287")]
    public async Task With_no_backup_folder_chosen_nothing_is_deleted()
    {
        using AppWorld world = AppWorld.CreateWithoutBackupFolder(("alpha", "Alpha Quest"));
        string archive = Path.Combine(world.Root, "backups", "alpha", "mine.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(archive)!);
        await File.WriteAllTextAsync(archive, "archive", Ct);
        var engine = new ShellEngine(world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(world.CatalogPath, Ct);
        Result<string> root = engine.ResolveBackupRoot(load);
        Assert.False(root.IsSuccess);

        Result<string> result = await engine.DeleteArchiveAsync(load, Alpha, archive, Ct);

        Assert.False(result.IsSuccess);
        Assert.Equal(root.Error!.Code, result.Error!.Code);
        Assert.True(File.Exists(archive));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-287")]
    public async Task An_archive_folder_that_cannot_be_listed_is_unreadable_and_nothing_is_deleted()
    {
        string archive = Write("backups", "alpha", "mine.zip");
        var engine = new ShellEngine(_world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(_world.CatalogPath, Ct);
        string listed = Listed(engine, load, "mine.zip");

        var folder = new DirectoryInfo(Path.GetDirectoryName(listed)!);
        var deny = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny);
        DirectorySecurity security = folder.GetAccessControl();
        security.AddAccessRule(deny);
        folder.SetAccessControl(security);
        Result<string> result;
        try
        {
            Assert.False(engine.ListArchives(engine.ResolveBackupRoot(load).Value, Alpha).Readable);
            result = await engine.DeleteArchiveAsync(load, Alpha, listed, Ct);
        }
        finally
        {
            security.RemoveAccessRule(deny);
            folder.SetAccessControl(security);
        }

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ArchiveUnreadable, result.Error!.Code);
        Assert.True(File.Exists(archive));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-287")]
    public async Task A_delete_cancelled_before_it_starts_keeps_the_archive()
    {
        string archive = Write("backups", "alpha", "mine.zip");
        var engine = new ShellEngine(_world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(_world.CatalogPath, Ct);
        string listed = Listed(engine, load, "mine.zip");
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync();

        Result<string> result = await engine.DeleteArchiveAsync(load, Alpha, listed, cancel.Token);

        Assert.True(result.IsCancelled);
        Assert.True(File.Exists(archive));
    }

    // ---- the flow (BHV-UI-288 to 290)

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static readonly DateTime Older = new(2026, 11, 9, 8, 15, 0, DateTimeKind.Unspecified);

    private static readonly DateTime Newer = new(2026, 12, 10, 18, 30, 0, DateTimeKind.Unspecified);

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static GameId Id(string id) => GameId.Create(id)!;

    // Two games with two backups each; a delete takes its archive out of the listing, as the disk would.
    private static FakeEngine TwoGames()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"), ("beta", "Beta Saga"));
        engine.Listing = game => new ArchiveListing(
            true,
            [.. new[] { Reports.Archive(game.Value, Newer), Reports.Archive(game.Value, Older, size: 4096) }
                .Where(archive => !engine.Deleted.Any(deleted => deleted.Path == archive.FullPath))]);
        return engine;
    }

    private static async Task<ShellViewModel> ShownAsync(FakeEngine engine, FakeDialogs dialogs, CommandGate gate)
    {
        ShellViewModel shell = ShellRig.Create(engine, new InlineDispatcher(), TimeProvider.System, "C:/fake/games.json", gate: gate, dialogs: dialogs);
        await shell.LoadAsync(Ct);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        shell.Rows.SelectOnly(Id("alpha"));
        await shell.Detail.ListingTask.WaitAsync(Timeout, Ct);
        Assert.Equal(2, shell.Detail.Backups.Count);
        return shell;
    }

    // Presses the delete button of a backup of the selected game and waits for the flow to end.
    private static async Task PressAsync(ShellViewModel shell, BackupEntry entry)
    {
        Assert.True(shell.DeleteBackup.Command.CanExecute(entry), "The delete button is off.");
        shell.DeleteBackup.Command.Execute(entry);
        await shell.FlowTask.WaitAsync(Timeout, Ct);
        await shell.Detail.ListingTask.WaitAsync(Timeout, Ct);
    }

    private static FakeDialogs Confirming(CommandGate gate) => new(gate) { Answer = request => request.Buttons.Any(button => button.Id == "delete") ? "delete" : "close" };

    private static JournalEntry Journal(string game, JournalCondition condition = JournalCondition.Valid, bool unreadable = false) =>
        condition == JournalCondition.Valid
            ? new JournalEntry(
                "C:/fake/localdata/journals/a.json",
                condition,
                new RestorePlan("a", Id(game), game, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), "C:/fake/saves/" + game, "C:/fake/saves/" + game, "s", "o", "t", "x.zip", Older, null, "C:/fake/backups", true),
                null)
            : new JournalEntry("C:/fake/localdata/journals/a.json", condition, null, "refused", unreadable);

    [Fact]
    [Trait("Behavior", "BHV-UI-288")]
    public async Task The_question_names_the_date_the_size_the_game_and_the_folder_and_Cancel_is_the_default()
    {
        FakeEngine engine = TwoGames();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        using ShellViewModel shell = await ShownAsync(engine, dialogs, gate);
        BackupEntry older = shell.Detail.Backups[1];

        await PressAsync(shell, older);

        DialogRequest asked = Assert.Single(dialogs.Requests);
        Assert.Equal(Fmt(Strings.Delete_Title, older.DateText), asked.Title);
        Assert.Equal(DialogSeverity.Danger, asked.Severity);
        Assert.Equal([Fmt(Strings.Delete_Body, older.SizeText, "Alpha Quest", Path.GetDirectoryName(older.Archive.FullPath)!)], asked.Body);
        Assert.Equal(Strings.Delete_BodyOthers, asked.Note);
        Assert.Equal([Strings.Delete_Confirm, Strings.Shell_Cancel], asked.Buttons.Select(button => button.Text));
        Assert.Equal([DialogButtonRole.Danger, DialogButtonRole.Secondary], asked.Buttons.Select(button => button.Role));
        Assert.Equal("cancel", asked.DefaultId);
        Assert.Equal("cancel", asked.DismissId);
    }

    // The sentence that calms the player is true only while something is left.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [Trait("Behavior", "BHV-UI-288")]
    public async Task The_question_says_what_is_left_for_the_last_backup_and_for_a_game_without_saves(bool isOnly, bool hasNoSaves)
    {
        FakeEngine engine = TwoGames();
        if (hasNoSaves)
        {
            engine.StatusResult = game => Reports.Of(StatusVerdictKind.NoSaveData, SaveFolderState.NoSaves, game: game.Value);
        }

        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        using ShellViewModel shell = await ShownAsync(engine, dialogs, gate);
        if (isOnly)
        {
            engine.Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Newer)]);
            shell.Detail.Relist(Alpha);
            await shell.Detail.ListingTask.WaitAsync(Timeout, Ct);
        }

        await PressAsync(shell, shell.Detail.Backups[0]);

        DialogRequest asked = Assert.Single(dialogs.Requests);
        Assert.Equal(isOnly ? null : Strings.Delete_BodyOthersNoSaves, asked.Note);
        Assert.Equal(isOnly ? 2 : 1, asked.Body.Count);
        if (isOnly)
        {
            Assert.Equal(Fmt(hasNoSaves ? Strings.Delete_OnlyBackupNoSaves : Strings.Delete_OnlyBackup, "Alpha Quest"), asked.Body[1]);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Behavior", "BHV-UI-288")]
    public async Task Enter_and_Esc_delete_nothing(bool enter)
    {
        FakeEngine engine = TwoGames();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate) { Answer = enter ? null : request => request.DismissId };
        using ShellViewModel shell = await ShownAsync(engine, dialogs, gate);
        long version = engine.Queue.Current.Version;

        await PressAsync(shell, shell.Detail.Backups[1]);

        Assert.Single(dialogs.Requests);
        Assert.Empty(engine.Deleted);
        Assert.Equal(version, engine.Queue.Current.Version);
        Assert.False(shell.Snackbar.IsVisible);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-289")]
    public async Task Confirming_deletes_that_one_archive_as_a_Delete_operation_lists_the_rest_and_checks_the_game_again()
    {
        FakeEngine engine = TwoGames();
        OperationKind? during = null;
        engine.DeleteResult = (_, path) =>
        {
            during = engine.Queue.Current.Kind;
            return Result.Ok(path);
        };
        var gate = new CommandGate();
        FakeDialogs dialogs = Confirming(gate);
        using ShellViewModel shell = await ShownAsync(engine, dialogs, gate);
        BackupEntry older = shell.Detail.Backups[1];
        int checks = engine.CheckCalls("alpha");

        await PressAsync(shell, older);

        Assert.Equal([("alpha", older.Archive.FullPath)], engine.Deleted);
        Assert.Equal(OperationKind.Delete, during);
        Assert.Equal(older.DateText == shell.Detail.Backups[0].DateText ? 2 : 1, shell.Detail.Backups.Count);
        Assert.Equal(checks + 1, engine.CheckCalls("alpha"));
        Assert.True(shell.Snackbar.IsVisible);
        Assert.Equal(Fmt(Strings.Delete_Done, older.DateText), shell.Snackbar.Text);
        Assert.Single(dialogs.Requests);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-289")]
    public async Task Another_selection_while_the_question_is_open_changes_nothing_about_what_is_deleted()
    {
        FakeEngine engine = TwoGames();
        var gate = new CommandGate();
        FakeDialogs dialogs = Confirming(gate);
        using ShellViewModel shell = await ShownAsync(engine, dialogs, gate);
        BackupEntry older = shell.Detail.Backups[1];
        dialogs.WhileOpen = async (_, token) =>
        {
            shell.Rows.SelectOnly(Id("beta"));
            await shell.Detail.ListingTask.WaitAsync(Timeout, token);
        };

        await PressAsync(shell, older);

        Assert.Equal([("alpha", older.Archive.FullPath)], engine.Deleted);
        Assert.Equal(Id("beta"), shell.Rows.SelectedGameId);
        Assert.Equal(2, shell.Detail.Backups.Count);
        Assert.All(shell.Detail.Backups, entry => Assert.Equal("beta", entry.Archive.Game.Value));
    }

    [Theory]
    [InlineData("lock", false)]
    [InlineData("journal of this game", false)]
    [InlineData("conflicting journal", false)]
    [InlineData("journals folder not readable", true)]
    [InlineData("journal not readable", true)]
    [InlineData("journal refused by the reader", true)]
    [InlineData("scan throws", true)]
    [Trait("Behavior", "BHV-UI-290")]
    public async Task While_a_restore_is_or_may_be_unfinished_the_delete_is_refused_and_says_why(string which, bool cannotCheck)
    {
        FakeEngine engine = TwoGames();
        var gate = new CommandGate();
        FakeDialogs dialogs = Confirming(gate);
        using ShellViewModel shell = await ShownAsync(engine, dialogs, gate);
        switch (which)
        {
            case "lock":
                shell.Rows.SetRestoreLocked(Id("alpha"), true);
                break;
            case "journal of this game":
                engine.Scan = new RecoveryScan(true, [Journal("beta"), Journal("alpha")]);
                break;
            case "conflicting journal":
                engine.Scan = new RecoveryScan(true, [Journal("alpha") with { Condition = JournalCondition.Conflicting }]);
                break;
            case "journals folder not readable":
                engine.Scan = new RecoveryScan(false, []);
                break;
            case "journal not readable":
                engine.Scan = new RecoveryScan(true, [Journal("beta"), Journal("alpha", JournalCondition.Invalid, unreadable: true)]);
                break;
            case "journal refused by the reader":
                engine.Scan = new RecoveryScan(true, [Journal("alpha", JournalCondition.Invalid)]);
                break;
            default:
                engine.ScanThrows = new UnauthorizedAccessException("denied");
                break;
        }

        long version = engine.Queue.Current.Version;

        await PressAsync(shell, shell.Detail.Backups[1]);

        DialogRequest refused = Assert.Single(dialogs.Requests);
        Assert.Equal(Fmt(cannotCheck ? Strings.Delete_CannotCheckTitle : Strings.Delete_LockedTitle, "Alpha Quest"), refused.Title);
        Assert.Equal([cannotCheck ? Strings.Delete_CannotCheckBody : Strings.Delete_LockedBody], refused.Body);
        Assert.Equal(DialogSeverity.Warning, refused.Severity);
        DialogButton close = Assert.Single(refused.Buttons);
        Assert.Equal(Strings.Dialog_Close, close.Text);
        Assert.True(close.IsDefault && close.IsDismiss);
        Assert.Empty(engine.Deleted);
        Assert.Equal(version, engine.Queue.Current.Version);
        Assert.False(shell.Snackbar.IsVisible);
    }

    [Theory]
    [InlineData("another game")]
    [InlineData("never published")]
    [Trait("Behavior", "BHV-UI-290")]
    public async Task A_journal_that_cannot_touch_this_game_does_not_stop_the_delete(string which)
    {
        FakeEngine engine = TwoGames();
        engine.Scan = new RecoveryScan(true, [which == "another game" ? Journal("beta") : Journal("alpha", JournalCondition.StagingOnly)]);
        var gate = new CommandGate();
        FakeDialogs dialogs = Confirming(gate);
        using ShellViewModel shell = await ShownAsync(engine, dialogs, gate);

        await PressAsync(shell, shell.Detail.Backups[1]);

        Assert.Equal(Strings.Delete_Confirm, Assert.Single(dialogs.Requests).Buttons[0].Text);
        Assert.Single(engine.Deleted);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-UI-290")]
    public async Task A_journal_that_appears_after_the_question_stops_the_operation_before_the_delete(bool scanThrows)
    {
        FakeEngine engine = TwoGames();
        var gate = new CommandGate();
        FakeDialogs dialogs = Confirming(gate);
        using ShellViewModel shell = await ShownAsync(engine, dialogs, gate);
        dialogs.WhileOpen = (request, _) =>
        {
            if (request.Buttons.Any(button => button.Id == "delete"))
            {
                if (scanThrows)
                {
                    engine.ScanThrows = new IOException("gone");
                }
                else
                {
                    engine.Scan = new RecoveryScan(true, [Journal("alpha")]);
                }
            }

            return Task.CompletedTask;
        };

        await PressAsync(shell, shell.Detail.Backups[1]);

        Assert.Equal(2, dialogs.Requests.Count);
        Assert.Equal([scanThrows ? Strings.Delete_CannotCheckBody : Strings.Delete_LockedBody], dialogs.Requests[1].Body);
        Assert.Empty(engine.Deleted);
        Assert.False(shell.Snackbar.IsVisible);
    }

    [Theory]
    [InlineData(nameof(ErrorCode.ArchiveLocked))]
    [InlineData(nameof(ErrorCode.ArchiveUnreadable))]
    [InlineData(nameof(ErrorCode.ArchiveNotFound))]
    [Trait("Behavior", "BHV-UI-289")]
    public async Task A_delete_that_fails_says_why_in_a_dialog_and_the_card_is_read_again(string code)
    {
        FakeEngine engine = TwoGames();
        OperationError error = null!;
        engine.DeleteResult = (_, path) =>
        {
            error = OperationError.Of((ErrorCode)typeof(ErrorCode).GetField(code)!.GetValue(null)!, path);
            return Result.Fail<string>(error);
        };
        int listings = 0;
        engine.Listing = game =>
        {
            Interlocked.Increment(ref listings);
            return new ArchiveListing(true, [Reports.Archive(game.Value, Newer), Reports.Archive(game.Value, Older)]);
        };
        var gate = new CommandGate();
        FakeDialogs dialogs = Confirming(gate);
        using ShellViewModel shell = await ShownAsync(engine, dialogs, gate);
        int before = Volatile.Read(ref listings);

        await PressAsync(shell, shell.Detail.Backups[1]);

        Assert.Equal(2, dialogs.Requests.Count);
        DialogRequest failed = dialogs.Requests[1];
        Assert.Equal(Fmt(Strings.Delete_Failed_Title, "Alpha Quest"), failed.Title);
        Assert.Equal(DialogSeverity.Error, failed.Severity);
        // Access denied is worded for a delete; the text of the code speaks of opening the backup.
        Assert.Equal([error.Code == ErrorCode.ArchiveUnreadable ? Strings.Delete_NoAccess : Messages.Describe(error)], failed.Body);
        Assert.Equal(Strings.Dialog_Close, Assert.Single(failed.Buttons).Text);
        Assert.True(Volatile.Read(ref listings) > before, "The card was not read again.");
        Assert.False(shell.Snackbar.IsVisible);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-289")]
    public async Task A_cancel_before_the_delete_leaves_the_archive_and_says_nothing()
    {
        FakeEngine engine = TwoGames();
        // The second scan is the one inside the operation.
        engine.DuringScan = number =>
        {
            if (number == 2)
            {
                engine.Queue.CancelCurrent();
            }
        };
        var gate = new CommandGate();
        FakeDialogs dialogs = Confirming(gate);
        using ShellViewModel shell = await ShownAsync(engine, dialogs, gate);

        await PressAsync(shell, shell.Detail.Backups[1]);

        Assert.Empty(engine.Deleted);
        Assert.Single(dialogs.Requests);
        Assert.False(shell.Snackbar.IsVisible);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-289")]
    public async Task A_cancel_that_comes_after_the_delete_still_says_it_was_deleted()
    {
        FakeEngine engine = TwoGames();
        engine.DeleteResult = (_, path) =>
        {
            engine.Queue.CancelCurrent();
            return Result.Ok(path);
        };
        var gate = new CommandGate();
        using ShellViewModel shell = await ShownAsync(engine, Confirming(gate), gate);
        BackupEntry older = shell.Detail.Backups[1];

        await PressAsync(shell, older);

        Assert.Equal(Fmt(Strings.Delete_Done, older.DateText), shell.Snackbar.Text);
        Assert.Single(shell.Detail.Backups);
    }

    // Without the second look the row would go on saying "Backed up" for a backup that is gone.
    [Fact]
    [Trait("Behavior", "BHV-UI-289")]
    public async Task A_cancel_of_the_check_after_the_delete_has_the_game_checked_again()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        engine.Listing = game => new ArchiveListing(true, engine.Deleted.IsEmpty ? [Reports.Archive(game.Value, Newer)] : []);
        engine.StatusResult = game => engine.Deleted.IsEmpty
            ? Reports.Of(StatusVerdictKind.UpToDate, newest: Newer, game: game.Value)
            : Reports.Of(StatusVerdictKind.NeverBackedUp, game: game.Value);
        var gate = new CommandGate();
        using ShellViewModel shell = ShellRig.Create(engine, new InlineDispatcher(), TimeProvider.System, "C:/fake/games.json", gate: gate, dialogs: Confirming(gate));
        await shell.LoadAsync(Ct);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        shell.Rows.SelectOnly(Id("alpha"));
        await shell.Detail.ListingTask.WaitAsync(Timeout, Ct);
        RowViewModel row = shell.Rows.Find(Id("alpha"))!;
        Assert.Equal(GameStateKind.Current, row.State.Kind);
        FakeEngine.Gate held = engine.HoldCheck("alpha");

        shell.DeleteBackup.Command.Execute(Assert.Single(shell.Detail.Backups));
        await held.Entered.Task.WaitAsync(Timeout, Ct);
        shell.CancelCommand.Execute(null);
        await shell.FlowTask.WaitAsync(Timeout, Ct);

        DateTime end = DateTime.UtcNow + Timeout;
        while (row.State.Kind == GameStateKind.Current && DateTime.UtcNow < end)
        {
            await Task.Delay(10, Ct);
        }

        Assert.Equal(GameStateKind.Never, row.State.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-289")]
    public async Task A_queue_that_got_busy_while_the_question_was_open_is_said_and_nothing_is_deleted()
    {
        FakeEngine engine = TwoGames();
        var held = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new CommandGate();
        FakeDialogs dialogs = Confirming(gate);
        using ShellViewModel shell = await ShownAsync(engine, dialogs, gate);
        dialogs.WhileOpen = (_, _) =>
        {
            Assert.True(engine.Queue.TryStart(new OperationRequest(OperationKind.Backup, (_, _) => held.Task)).IsStarted);
            return Task.CompletedTask;
        };

        await PressAsync(shell, shell.Detail.Backups[1]);
        held.SetResult();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);

        Assert.Empty(engine.Deleted);
        Assert.Equal(Strings.Delete_Busy, shell.Snackbar.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-288")]
    public async Task The_delete_button_is_off_while_something_runs_and_while_a_dialog_is_open()
    {
        FakeEngine engine = TwoGames();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        using ShellViewModel shell = await ShownAsync(engine, dialogs, gate);
        BackupEntry older = shell.Detail.Backups[1];
        Assert.True(shell.DeleteBackup.Command.CanExecute(older));

        bool? whileAsked = null;
        dialogs.WhileOpen = (_, _) =>
        {
            whileAsked = shell.DeleteBackup.Command.CanExecute(older);
            return Task.CompletedTask;
        };
        await PressAsync(shell, older);
        Assert.False(whileAsked);

        FakeEngine.Gate hold = engine.HoldBackUp("alpha");
        shell.BackUpCommand.Execute(null);
        await hold.Entered.Task.WaitAsync(Timeout, Ct);
        Assert.False(shell.DeleteBackup.Command.CanExecute(older));
        hold.Release();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
    }

    [Theory]
    [InlineData(BackupRootPresence.VolumeOffline)]
    [InlineData(BackupRootPresence.FolderMissing)]
    [Trait("Behavior", "BHV-UI-288")]
    public async Task The_delete_button_is_off_while_the_backup_folder_cannot_be_reached(BackupRootPresence presence)
    {
        FakeEngine engine = TwoGames();
        var gate = new CommandGate();
        using ShellViewModel shell = await ShownAsync(engine, new FakeDialogs(gate), gate);
        BackupEntry older = shell.Detail.Backups[1];
        int raised = 0;
        shell.DeleteBackup.Command.CanExecuteChanged += (_, _) => Interlocked.Increment(ref raised);

        engine.Presence = presence;
        shell.RefreshCommand.Execute(null);
        await shell.RefreshTask.WaitAsync(Timeout, Ct);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);

        Assert.False(shell.DeleteBackup.Command.CanExecute(older));
        Assert.True(raised > 0, "The button was not told to look again.");
    }

    private sealed class InlineDispatcher : IUiDispatcher
    {
        public void Post(Action action) => action();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-290")]
    public void Both_refusals_name_the_next_step()
    {
        // The app asks about an unfinished restore, and shows a record it cannot read, only when it starts.
        Assert.Contains("start it again", Strings.Delete_LockedBody, StringComparison.Ordinal);
        Assert.Contains("start it again", Strings.Delete_CannotCheckBody, StringComparison.Ordinal);
    }
}
