using System.Globalization;
using System.Text;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-05, T-07-24: every change of the games list goes through one service that runs the real <see cref="CatalogSession"/> in a queued
/// operation and turns each refusal into a dialog. The tests run it over the real engine on a temp folder and compare the bytes of the
/// catalog file before and after every refusal: a refused change leaves the file exactly as it was.
/// </summary>
public sealed class CatalogChangesTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static CatalogEdit AddEmber => new(CatalogEditKind.AddGame, "Ember Hollow", 1);

    private static Func<CatalogData, CatalogData> AddGame(string id, string name, string saveDir) =>
        data => data with { Games = [.. data.Games, new CatalogGame(id, name, saveDir)] };

    [Fact]
    [Trait("Behavior", "BHV-UI-154")]
    public async Task A_change_runs_as_a_CatalogWrite_operation_writes_the_file_and_shows_what_the_session_holds_afterwards()
    {
        using var setup = await Setup.OpenAsync(AppWorld.Create(("alpha", "Alpha Quest")));
        OperationKind? kindDuringChange = null;
        string folder = Path.Combine(setup.World.Root, "elsewhere").Replace('\\', '/');

        CatalogChangeResult result = await setup.Changes.ApplyAsync(
            data =>
            {
                kindDuringChange = setup.Engine.Queue.Current.Kind;
                return data with { BackupRootTemplate = folder };
            },
            new CatalogEdit(CatalogEditKind.ChangeBackupFolder, null, 0),
            Ct);

        Assert.Equal(CatalogChangeOutcome.Saved, result.Outcome);
        Assert.Equal(OperationKind.CatalogWrite, kindDuringChange);
        Assert.Contains("\"backupRoot\": \"" + folder + "\"", Encoding.UTF8.GetString(setup.Bytes()), StringComparison.Ordinal);
        CatalogLoad shown = Assert.Single(setup.Shown);
        Assert.Same(setup.Engine.CurrentCatalog, shown);
        Assert.Equal(folder, shown.Data.BackupRootTemplate);
        Assert.Empty(setup.Dialogs.Requests);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-154")]
    [Trait("Behavior", "BHV-UI-286")]
    public async Task A_change_that_finds_nothing_to_do_writes_nothing_and_shows_the_list_the_session_holds()
    {
        using var setup = await Setup.OpenAsync(AppWorld.Create(("alpha", "Alpha Quest")));
        byte[] before = setup.Bytes();

        CatalogChangeResult result = await setup.Changes.ApplyAsync(_ => null, AddEmber, Ct);

        Assert.Equal(CatalogChangeOutcome.Unchanged, result.Outcome);
        Assert.Equal(before, setup.Bytes());
        Assert.Same(setup.Engine.CurrentCatalog, Assert.Single(setup.Shown));
        Assert.Empty(setup.Dialogs.Requests);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-154")]
    public async Task A_change_cannot_start_while_another_operation_runs_and_the_file_stays_as_it_was()
    {
        using var setup = await Setup.OpenAsync(AppWorld.Create(("alpha", "Alpha Quest")));
        byte[] before = setup.Bytes();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        StartResult busy = setup.Engine.Queue.TryStart(new OperationRequest(OperationKind.Backup, (_, token) => release.Task.WaitAsync(token)));
        Assert.True(busy.IsStarted);
        bool changeRan = false;

        CatalogChangeResult result = await setup.Changes.ApplyAsync(
            data =>
            {
                changeRan = true;
                return data;
            },
            AddEmber,
            Ct);

        Assert.Equal(CatalogChangeOutcome.Busy, result.Outcome);
        Assert.False(changeRan);
        Assert.Equal(before, setup.Bytes());
        Assert.Empty(setup.Dialogs.Requests);
        Assert.Empty(setup.Shown);
        release.SetResult();
        await setup.Engine.Queue.Drained.WaitAsync(Timeout, Ct);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-156")]
    public async Task A_file_changed_outside_is_not_overwritten_names_the_refused_act_and_shows_the_reloaded_list()
    {
        using var setup = await Setup.OpenAsync(AppWorld.Create(("alpha", "Alpha Quest")));
        string outside = (await File.ReadAllTextAsync(setup.World.CatalogPath, Ct)).Replace("Alpha Quest", "Alpha Quest II", StringComparison.Ordinal);
        await File.WriteAllTextAsync(setup.World.CatalogPath, outside, Ct);
        byte[] before = setup.Bytes();

        CatalogChangeResult result = await setup.Changes.ApplyAsync(AddGame("ember", "Ember Hollow", "C:/saves/ember"), AddEmber, Ct);

        Assert.Equal(CatalogChangeOutcome.Refused, result.Outcome);
        Assert.Equal(ErrorCode.CatalogChangedExternally, result.Error!.Code);
        Assert.Equal(before, setup.Bytes());
        Assert.False(File.Exists(setup.World.CatalogPath + ".bak"));

        DialogRequest dialog = Assert.Single(setup.Dialogs.Requests);
        Assert.Equal(Strings.Dialog_ChangedOutside_Title, dialog.Title);
        Assert.Equal(DialogSeverity.Warning, dialog.Severity);
        string body = Assert.Single(dialog.Body);
        Assert.Contains("games.json", body, StringComparison.Ordinal);
        Assert.DoesNotContain(setup.World.Root, body, StringComparison.Ordinal);
        Assert.EndsWith("Please add Ember Hollow again.", body, StringComparison.Ordinal);
        Assert.Equal([Strings.Dialog_OpenGamesList, Strings.Dialog_Close], dialog.Buttons.Select(button => button.Text));
        Assert.Equal("close", dialog.DefaultId);

        CatalogLoad shown = Assert.Single(setup.Shown);
        Assert.Equal("Alpha Quest II", Assert.Single(shown.Data.Games).DisplayName);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-156")]
    public async Task A_list_that_was_opened_while_the_change_looked_at_the_disk_does_not_get_the_games_of_the_list_before()
    {
        using var setup = await Setup.OpenAsync(AppWorld.Create(("alpha", "Alpha Quest")));
        string other = Path.Combine(setup.World.Root, "other.json");
        await File.WriteAllTextAsync(other, (await File.ReadAllTextAsync(setup.World.CatalogPath, Ct)).Replace("Alpha Quest", "Retro One", StringComparison.Ordinal), Ct);
        byte[] before = setup.Bytes();
        byte[] otherBefore = await File.ReadAllBytesAsync(other, Ct);

        CatalogChangeResult result = await setup.Changes.ApplyAsync(
            async (data, token) =>
            {
                await setup.Engine.LoadCatalogAsync(other, token);
                return data with { Games = [.. data.Games, new CatalogGame("ember", "Ember Hollow", "C:/saves/ember")] };
            },
            AddEmber,
            Ct);

        Assert.Equal(CatalogChangeOutcome.Refused, result.Outcome);
        Assert.Equal(ErrorCode.CatalogChangedExternally, result.Error!.Code);
        Assert.Equal(otherBefore, await File.ReadAllBytesAsync(other, Ct));
        Assert.Equal(before, setup.Bytes());
        Assert.EndsWith("Please add Ember Hollow again.", Assert.Single(Assert.Single(setup.Dialogs.Requests).Body), StringComparison.Ordinal);
        Assert.Equal("Retro One", Assert.Single(Assert.Single(setup.Shown).Data.Games).DisplayName);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-156")]
    public void Every_kind_of_change_has_its_own_Please_again_sentence_that_names_what_it_needs()
    {
        foreach (CatalogEditKind kind in Enum.GetValues<CatalogEditKind>())
        {
            string text = CatalogChanges.Again(new CatalogEdit(kind, "Ember Hollow", 3));

            Assert.StartsWith("Please ", text, StringComparison.Ordinal);
            Assert.EndsWith(" again.", text, StringComparison.Ordinal);
            string[] named = kind switch
            {
                CatalogEditKind.AddGames => ["3"],
                CatalogEditKind.ChangeBackupFolder => [],
                _ => ["Ember Hollow"],
            };
            foreach (string part in named)
            {
                Assert.Contains(part, text, StringComparison.Ordinal);
            }
        }

        Assert.Equal("Please add Ember Hollow again.", CatalogChanges.Again(AddEmber));
        Assert.Equal("Please choose the backup folder again.", CatalogChanges.Again(new CatalogEdit(CatalogEditKind.ChangeBackupFolder, null, 0)));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-157")]
    public async Task Damaged_entries_refuse_the_change_list_their_lines_and_leave_the_file_alone()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        string save = world.SaveFolder("alpha").Replace('\\', '/');
        string root = world.BackupRoot.Replace('\\', '/');
        await File.WriteAllTextAsync(
            world.CatalogPath,
            $$"""
            {
              "backupRoot": "{{root}}",
              "games": [
                { "id": "alpha", "displayName": "Alpha Quest", "saveDirTemplate": "{{save}}" },
                { "id": "broken", "displayName": "Broken" },
                { "id": "second", "displayName": "Second" }
              ]
            }
            """,
            Ct);
        using var setup = await Setup.OpenAsync(world);
        byte[] before = setup.Bytes();
        int[] lines = [.. setup.Engine.CurrentCatalog.Problems.Where(problem => problem.Line is not null).Select(problem => problem.Line!.Value)];
        Assert.NotEmpty(lines);

        CatalogChangeResult result = await setup.Changes.ApplyAsync(AddGame("ember", "Ember Hollow", "C:/saves/ember"), AddEmber, Ct);

        Assert.Equal(CatalogChangeOutcome.Refused, result.Outcome);
        Assert.Equal(ErrorCode.CatalogHasDamagedEntries, result.Error!.Code);
        Assert.Equal(before, setup.Bytes());
        Assert.False(File.Exists(world.CatalogPath + ".bak"));

        DialogRequest dialog = Assert.Single(setup.Dialogs.Requests);
        Assert.Equal(Strings.Dialog_DamagedEntries_Title, dialog.Title);
        string body = Assert.Single(dialog.Body);
        string expectedLines = string.Join(", ", lines.Select(line => Fmt(Strings.CatalogDamagedLine, line)));
        Assert.Contains("(" + expectedLines + ")", body, StringComparison.Ordinal);
        Assert.Contains("games.json", body, StringComparison.Ordinal);
        Assert.Equal([Strings.Dialog_OpenGamesList, Strings.Dialog_Close], dialog.Buttons.Select(button => button.Text));
        Assert.Equal("open", dialog.DefaultId);
        Assert.False(dialog.Buttons[0].Closes);
        dialog.Buttons[0].Run!();
        Assert.Equal(1, setup.GamesListOpened);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-157")]
    public async Task A_read_only_games_list_is_refused_with_the_failure_text_and_its_path()
    {
        using var setup = await Setup.OpenAsync(AppWorld.Create(("alpha", "Alpha Quest")));
        byte[] before = setup.Bytes();
        File.SetAttributes(setup.World.CatalogPath, FileAttributes.ReadOnly);
        try
        {
            CatalogChangeResult result = await setup.Changes.ApplyAsync(AddGame("ember", "Ember Hollow", "C:/saves/ember"), AddEmber, Ct);

            Assert.Equal(CatalogChangeOutcome.Refused, result.Outcome);
            Assert.Equal(ErrorCode.CatalogWriteFailed, result.Error!.Code);
            Assert.Equal(before, setup.Bytes());
            DialogRequest dialog = Assert.Single(setup.Dialogs.Requests);
            Assert.Equal(Strings.Dialog_CatalogNotSaved_Title, dialog.Title);
            Assert.Equal(DialogSeverity.Error, dialog.Severity);
            Assert.Contains(setup.World.CatalogPath, Assert.Single(dialog.Body), StringComparison.Ordinal);
            Assert.Equal(Strings.Dialog_Close, Assert.Single(dialog.Buttons).Text);
            Assert.Empty(setup.Shown);
        }
        finally
        {
            File.SetAttributes(setup.World.CatalogPath, FileAttributes.Normal);
        }
    }

    [Theory]
    [InlineData("saves")]
    [InlineData("saves/alpha")]
    [InlineData("")]
    [Trait("Behavior", "BHV-UI-155")]
    public async Task A_backup_folder_that_overlaps_a_save_folder_is_refused_by_the_writer_and_names_the_folder(string relative)
    {
        using var setup = await Setup.OpenAsync(AppWorld.Create(("alpha", "Alpha Quest")));
        byte[] before = setup.Bytes();
        string folder = Path.Combine(setup.World.Root, relative).TrimEnd('\\', '/').Replace('\\', '/');

        CatalogChangeResult result = await setup.Changes.ApplyAsync(
            data => data with { BackupRootTemplate = folder },
            new CatalogEdit(CatalogEditKind.ChangeBackupFolder, null, 0),
            Ct);

        Assert.Equal(CatalogChangeOutcome.Refused, result.Outcome);
        Assert.True(result.Error!.Code is ErrorCode.LayoutSaveFolderContainsBackup or ErrorCode.LayoutSaveFolderInsideBackup);
        Assert.Equal(before, setup.Bytes());
        DialogRequest dialog = Assert.Single(setup.Dialogs.Requests);
        Assert.Equal(Strings.Dialog_CatalogNotSaved_Title, dialog.Title);
        string body = Assert.Single(dialog.Body);
        Assert.Contains("overlaps the save folder", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Choose the game's own save folder", body, StringComparison.Ordinal);
        Assert.Contains(result.Error.Arguments[0], body, StringComparison.Ordinal);
        Assert.Empty(setup.Shown);
    }

    private sealed class Setup : IDisposable
    {
        private Setup(AppWorld world, ShellEngine engine, FakeDialogs dialogs, CatalogChanges changes)
        {
            World = world;
            Engine = engine;
            Dialogs = dialogs;
            Changes = changes;
        }

        public AppWorld World { get; }

        public ShellEngine Engine { get; }

        public FakeDialogs Dialogs { get; }

        public CatalogChanges Changes { get; }

        public List<CatalogLoad> Shown { get; } = [];

        public int GamesListOpened { get; set; }

        public byte[] Bytes() => File.ReadAllBytes(World.CatalogPath);

        public static async Task<Setup> OpenAsync(AppWorld world)
        {
            var engine = new ShellEngine(world.Engine);
            await engine.LoadCatalogAsync(world.CatalogPath, Ct);
            var dialogs = new FakeDialogs();
            Setup? setup = null;
            var changes = new CatalogChanges(
                engine,
                dialogs,
                world.CatalogPath,
                load =>
                {
                    setup!.Shown.Add(load);
                    return Task.CompletedTask;
                },
                () => setup!.GamesListOpened++);
            setup = new Setup(world, engine, dialogs, changes);
            return setup;
        }

        public void Dispose() => World.Dispose();
    }
}
