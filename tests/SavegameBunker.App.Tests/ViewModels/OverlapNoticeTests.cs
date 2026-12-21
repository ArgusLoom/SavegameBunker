using System.Globalization;
using System.Text;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-07, UI-SPEC section 6 (G2, G7, G8): a game whose save folder and backup folder overlap, whose save folder path does not work, or
/// whose layout could not be checked shows one notice that says why in plain words and names the one button that fixes it. The tests
/// cover the words, the order when several causes meet, and, over the real engine, which folder pairs are an overlap and which are not.
/// </summary>
public sealed class OverlapNoticeTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static GameState State(StatusReport report, LayoutVerdict? layout) => GameState.From(report, layout, BackupRootPresence.Available);

    private static StatusReport Report(SaveFolderState save = SaveFolderState.Found) =>
        Reports.Of(StatusVerdictKind.Changed, save, newest: new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Unspecified));

    private static LayoutOverlap Contains() => new LayoutOverlap(OverlapRelation.SaveFolderContainsBackup, "C:/saves/alpha", "C:/saves/alpha/backups");

    private static LayoutOverlap Inside() => new LayoutOverlap(OverlapRelation.SaveFolderInsideBackup, "C:/backups/alpha", "C:/backups");

    [Fact]
    [Trait("Behavior", "BHV-UI-200")]
    public void A_save_folder_that_holds_the_backup_folder_says_so_names_both_paths_and_offers_Change_save_folder_with_a_link()
    {
        DetailNotice? notice = BlockedNotice.For(State(Report(), Contains()), "Alpha Quest");

        Assert.NotNull(notice);
        Assert.Equal(NoticeSeverity.Error, notice.Severity);
        Assert.Equal(Fmt(Strings.Notice_Overlap_Contains, "Alpha Quest", "C:/saves/alpha", "C:/saves/alpha/backups"), notice.Message);
        Assert.Contains("C:/saves/alpha", notice.Message, StringComparison.Ordinal);
        Assert.Contains("C:/saves/alpha/backups", notice.Message, StringComparison.Ordinal);
        Assert.Equal(Strings.Menu_ChangeSaveFolder, notice.ActionText);
        Assert.Equal(NoticeAction.ChangeSaveFolder, notice.Action);
        Assert.Equal(Strings.Notice_ChooseOtherBackupFolder, notice.LinkText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-200")]
    public void A_save_folder_inside_the_backup_folder_says_it_is_inside()
    {
        DetailNotice? notice = BlockedNotice.For(State(Report(), Inside()), "Alpha Quest");

        Assert.NotNull(notice);
        Assert.Equal(Fmt(Strings.Notice_Overlap_Inside, "Alpha Quest", "C:/backups/alpha", "C:/backups"), notice.Message);
        Assert.Equal(NoticeAction.ChangeSaveFolder, notice.Action);
        Assert.Equal(Strings.Notice_ChooseOtherBackupFolder, notice.LinkText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-201")]
    public void A_save_folder_path_that_does_not_work_offers_the_same_fix_without_the_link()
    {
        DetailNotice? notice = BlockedNotice.For(State(Report(SaveFolderState.PathError), null), "Alpha Quest");

        Assert.NotNull(notice);
        Assert.Equal(NoticeSeverity.Error, notice.Severity);
        Assert.Equal(Strings.Notice_PathError, notice.Message);
        Assert.Equal(Strings.Menu_ChangeSaveFolder, notice.ActionText);
        Assert.Equal(NoticeAction.ChangeSaveFolder, notice.Action);
        Assert.Null(notice.LinkText);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-201")]
    public void A_folder_that_could_not_be_checked_offers_Check_again()
    {
        DetailNotice? notice = BlockedNotice.For(State(Report(), Reports.Unknown()), "Alpha Quest");

        Assert.NotNull(notice);
        Assert.Equal(NoticeSeverity.Warning, notice.Severity);
        Assert.Equal(Messages.Describe(OperationError.Of(ErrorCode.LayoutUnknown, "Z:/saves/alpha")), notice.Message);
        Assert.Equal(Strings.Band_CheckAgain, notice.ActionText);
        Assert.Equal(NoticeAction.CheckAgain, notice.Action);
        Assert.Null(notice.LinkText);
    }

    [Theory]
    [InlineData(StatusVerdictKind.UpToDate)]
    [InlineData(StatusVerdictKind.Changed)]
    [InlineData(StatusVerdictKind.NotFullyChecked)]
    [InlineData(StatusVerdictKind.LastBackupPartial)]
    [InlineData(StatusVerdictKind.NeverBackedUp)]
    [InlineData(StatusVerdictKind.NoSaveData)]
    [InlineData(StatusVerdictKind.BackupFolderNotAvailable)]
    [Trait("Behavior", "BHV-UI-200")]
    public void A_game_that_is_not_blocked_has_no_notice_whatever_its_verdict(StatusVerdictKind verdict)
    {
        StatusReport report = Reports.Of(verdict, newest: new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Unspecified));

        Assert.Null(BlockedNotice.For(State(report, Reports.Disjoint()), "Alpha Quest"));
        Assert.Null(BlockedNotice.For(GameState.Checking, "Alpha Quest"));
    }

    [Theory]
    [InlineData("path", "overlap", "path")]
    [InlineData("path", "unknown", "path")]
    [InlineData("ok", "overlap", "overlap")]
    [InlineData("ok", "unknown", "unknown")]
    [InlineData("path", "none", "path")]
    [InlineData("ok", "none", "")]
    [Trait("Behavior", "BHV-UI-202")]
    public void One_game_shows_one_notice_path_error_before_overlap_before_cant_check(string save, string layout, string expected)
    {
        StatusReport report = Report(save == "path" ? SaveFolderState.PathError : SaveFolderState.Found);
        LayoutVerdict? verdict = layout switch
        {
            "overlap" => Contains(),
            "unknown" => Reports.Unknown(),
            _ => null,
        };

        DetailNotice? notice = BlockedNotice.For(State(report, verdict), "Alpha Quest");

        string actual = notice switch
        {
            null => string.Empty,
            { Message: var message } when message == Strings.Notice_PathError => "path",
            { Action: NoticeAction.ChangeSaveFolder } => "overlap",
            _ => "unknown",
        };
        Assert.Equal(expected, actual);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-202")]
    public async Task In_the_pane_the_blocked_notice_comes_first_and_a_leftover_warning_stands_beside_it()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            Layout = [new GameLayout(GameId.Create("alpha")!, Contains())],
            StatusResult = game => Reports.Of(StatusVerdictKind.Changed, SaveFolderState.PathError, game: game.Value),
        };
        engine.Leftovers.Add(new GameLeftover(GameId.Create("alpha")!, "Alpha Quest", new LeftoverFolder("C:/fake/saves/alpha.old-1", LeftoverKind.Old)));
        var ui = new ManualDispatcher();
        using ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json");
        Task start = shell.StartAsync();
        while (!start.IsCompleted)
        {
            ui.RunPending();
            await Task.Delay(5, Ct);
        }

        await start;
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        shell.Rows.SelectOnly(GameId.Create("alpha")!);
        ui.RunPending();

        // The status says "path error" and the layout says "overlap": the path error is the one blocked notice, and it is first.
        Assert.Equal(2, shell.Detail.Notices.Count);
        Assert.Equal(Strings.Notice_PathError, shell.Detail.Notices[0].Message);
        Assert.Equal(NoticeAction.OpenFolder, shell.Detail.Notices[1].Action);
        Assert.Single(shell.Detail.Notices, notice => notice.Action != NoticeAction.OpenFolder);
    }

    // ---- which folder pairs overlap, on the real engine and real folders

    private static async Task<CatalogLoad> LoadAsync(AppWorld world, string? backupRoot, string saveFolder)
    {
        string root = backupRoot is null ? string.Empty : "\"backupRoot\": \"" + backupRoot.Replace('\\', '/') + "\", ";
        await File.WriteAllTextAsync(
            world.CatalogPath,
            $$"""{ {{root}}"games": [ { "id": "alpha", "displayName": "Alpha Quest", "saveDirTemplate": "{{saveFolder.Replace('\\', '/')}}" } ] }""",
            Ct);
        return await new ShellEngine(world.Engine).LoadCatalogAsync(world.CatalogPath, Ct);
    }

    private static DetailNotice? NoticeOf(CatalogLoad load)
    {
        GameLayout layout = Assert.Single(load.Layout);
        return BlockedNotice.For(State(Report(), layout.Verdict), "Alpha Quest");
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-200")]
    public async Task A_save_folder_that_only_shares_a_name_prefix_with_the_backup_folder_is_not_an_overlap_but_equal_inside_and_containing_are()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        string saves = Path.Combine(world.Root, "Saves");
        Directory.CreateDirectory(saves);

        Assert.Null(NoticeOf(await LoadAsync(world, Path.Combine(world.Root, "SavesBackup"), saves)));

        DetailNotice? equal = NoticeOf(await LoadAsync(world, saves, saves));
        DetailNotice? backupInside = NoticeOf(await LoadAsync(world, Path.Combine(saves, "backups"), saves));
        DetailNotice? saveInside = NoticeOf(await LoadAsync(world, world.Root, saves));

        Assert.NotNull(equal);
        Assert.Contains("contains your backup folder", equal.Message, StringComparison.Ordinal);
        Assert.NotNull(backupInside);
        Assert.Contains("contains your backup folder", backupInside.Message, StringComparison.Ordinal);
        Assert.NotNull(saveInside);
        Assert.Contains("is inside your backup folder", saveInside.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-200")]
    public async Task Without_a_backup_folder_no_game_is_called_overlapping()
    {
        using AppWorld world = AppWorld.CreateWithoutBackupFolder(("alpha", "Alpha Quest"));

        CatalogLoad load = await new ShellEngine(world.Engine).LoadCatalogAsync(world.CatalogPath, Ct);

        Assert.Null(NoticeOf(load));
        Assert.Null(load.Data.BackupRootTemplate);
    }
}
