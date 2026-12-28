using System.Globalization;
using System.Text;
using System.Text.Json;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-07, T-07-39: Change save folder is the one guided fix of a blocked game. The folder is looked at live against the game's own
/// save data and against the backup folder, Use this folder writes only that game's save folder through the catalog writer, and
/// Cancel writes nothing. The end-to-end cases run on the real engine and real folders.
/// </summary>
public sealed class ChangeSaveFolderFlowTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static GameId Id(string id) => GameId.Create(id)!;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static ChangeSaveFolderFlow FlowOver(IShellEngine engine, IShellDialogs? dialogs = null, FakePlatform? platform = null)
    {
        var changes = new CatalogChanges(engine, dialogs ?? new FakeDialogs(), "C:/fake/games.json", _ => Task.CompletedTask, () => { });
        return new ChangeSaveFolderFlow(engine, platform ?? new FakePlatform(), dialogs ?? new FakeDialogs(), new InlineDispatcher(), changes);
    }

    // ---- the live check of the typed folder

    [Fact]
    [Trait("Behavior", "BHV-UI-313")]
    public async Task The_top_of_a_drive_and_a_shared_folder_are_usable_with_a_warning()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        engine.SaveProbe = (_, text, _) => Task.FromResult(new SaveFolderProbe(text, SaveFolderKind.Found, 0, 0, null, null, false, "Beta Saga"));

        FolderCheck check = await FlowOver(engine).CheckAsync(engine.Catalog, Id("alpha"), @"D:\", Ct);

        Assert.Equal(FolderCheckKind.UsableWithWarning, check.Kind);
        Assert.Equal(
            string.Join(Environment.NewLine, Strings.SaveFolder_FoundEmpty, Fmt(Strings.SaveFolder_Shared, "Beta Saga"), Strings.SaveFolder_DriveRoot),
            check.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-313")]
    public async Task The_engine_names_another_game_whose_save_folder_is_the_same_inside_or_around_and_never_the_game_itself()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"), ("beta", "Beta Saga"));
        var engine = new ShellEngine(world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(world.CatalogPath, Ct);
        string beta = world.SaveFolder("beta");
        async Task<string?> SharedAsync(string folder) => (await engine.ProbeSaveFolderAsync(load, Id("alpha"), folder, Ct)).SharedWith;

        Assert.Equal("Beta Saga", await SharedAsync(beta.ToUpperInvariant() + "/"));
        Assert.Equal("Beta Saga", await SharedAsync(Path.Combine(beta, "slots")));
        Assert.Equal("Beta Saga", await SharedAsync(Path.GetDirectoryName(beta)!));
        Assert.Null(await SharedAsync(beta + "2"));
        Assert.Null(await SharedAsync(world.SaveFolder("alpha")));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-203")]
    public async Task A_folder_with_files_says_how_many_and_how_big_and_one_file_is_said_in_the_singular()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        ChangeSaveFolderFlow flow = FlowOver(engine);
        string size = SizeFormat.Describe(3_400_000, CultureInfo.CurrentCulture);

        FolderCheck many = await flow.CheckAsync(engine.Catalog, Id("alpha"), "D:/Saves/Alpha", Ct);
        engine.SaveProbe = (_, text, _) => Task.FromResult(new SaveFolderProbe(text, SaveFolderKind.Found, 1, 3_400_000, null, null, false));
        FolderCheck one = await flow.CheckAsync(engine.Catalog, Id("alpha"), "D:/Saves/Alpha", Ct);
        engine.SaveProbe = (_, text, _) => Task.FromResult(new SaveFolderProbe(text, SaveFolderKind.Found, 0, 0, null, null, false));
        FolderCheck none = await flow.CheckAsync(engine.Catalog, Id("alpha"), "D:/Saves/Alpha", Ct);

        Assert.Equal(new FolderCheck(FolderCheckKind.Usable, Fmt(Strings.SaveFolder_FoundMany, SizeFormat.Count(4, CultureInfo.CurrentCulture), size)), many);
        Assert.Equal(new FolderCheck(FolderCheckKind.Usable, Fmt(Strings.SaveFolder_FoundOne, size)), one);
        Assert.Equal(new FolderCheck(FolderCheckKind.Usable, Strings.SaveFolder_FoundEmpty), none);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-203")]
    public async Task A_folder_that_is_not_there_cannot_be_read_or_is_no_path_is_refused_with_its_own_line_and_the_check_asks_for_the_typed_game()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"), ("beta", "Beta Run"));
        ChangeSaveFolderFlow flow = FlowOver(engine);

        engine.SaveProbe = (_, text, _) => Task.FromResult(new SaveFolderProbe(text, SaveFolderKind.Missing, 0, 0, null, null, false));
        FolderCheck missing = await flow.CheckAsync(engine.Catalog, Id("beta"), "D:/nowhere", Ct);
        engine.SaveProbe = (_, text, _) => Task.FromResult(new SaveFolderProbe(text, SaveFolderKind.Unreadable, 0, 0, null, null, false));
        FolderCheck unreadable = await flow.CheckAsync(engine.Catalog, Id("beta"), "D:/locked", Ct);
        engine.SaveProbe = (_, _, _) => Task.FromResult(new SaveFolderProbe(null, SaveFolderKind.Missing, 0, 0, null, null, false));
        FolderCheck invalid = await flow.CheckAsync(engine.Catalog, Id("beta"), "???", Ct);
        engine.SaveProbe = (_, _, _) => throw new IOException("share is gone");
        FolderCheck failed = await flow.CheckAsync(engine.Catalog, Id("beta"), "Z:/x", Ct);
        FolderCheck blank = await flow.CheckAsync(engine.Catalog, Id("beta"), "   ", Ct);

        Assert.Equal(new FolderCheck(FolderCheckKind.Invalid, Strings.SaveFolder_Missing), missing);
        Assert.Equal(new FolderCheck(FolderCheckKind.CannotCheck, Strings.SaveFolder_Unreadable), unreadable);
        Assert.Equal(new FolderCheck(FolderCheckKind.Invalid, Strings.FolderChoice_Invalid), invalid);
        Assert.Equal(new FolderCheck(FolderCheckKind.CannotCheck, Strings.FolderChoice_CannotCheck), failed);
        Assert.Equal(new FolderCheck(FolderCheckKind.None, string.Empty), blank);
        Assert.All(engine.SaveProbes, probe => Assert.StartsWith("beta:", probe, StringComparison.Ordinal));
        Assert.Equal(4, engine.SaveProbes.Count);
    }

    [Theory]
    [InlineData(OverlapRelation.SaveFolderContainsBackup, ErrorCode.LayoutSaveFolderContainsBackup)]
    [InlineData(OverlapRelation.SaveFolderInsideBackup, ErrorCode.LayoutSaveFolderInsideBackup)]
    [Trait("Behavior", "BHV-UI-203")]
    public async Task A_folder_that_overlaps_the_backup_folder_is_refused_with_the_words_of_the_error_and_the_backup_folder_it_names(OverlapRelation relation, ErrorCode code)
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            SaveProbe = (_, text, _) => Task.FromResult(new SaveFolderProbe(text, SaveFolderKind.Found, 4, 100, new FolderOverlap("Alpha Quest", relation), "D:/Backups", false)),
        };
        ChangeSaveFolderFlow flow = FlowOver(engine);

        FolderCheck check = await flow.CheckAsync(engine.Catalog, Id("alpha"), "D:/Saves", Ct);

        Assert.Equal(FolderCheckKind.Overlap, check.Kind);
        Assert.Equal(Messages.Describe(OperationError.Of(code, "D:/Backups")), check.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-203")]
    public async Task A_check_that_could_not_finish_never_offers_the_folder()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            SaveProbe = (_, text, _) => Task.FromResult(new SaveFolderProbe(text, SaveFolderKind.Found, 4, 100, null, null, true)),
        };

        FolderCheck check = await FlowOver(engine).CheckAsync(engine.Catalog, Id("alpha"), "D:/Saves", Ct);

        Assert.Equal(new FolderCheck(FolderCheckKind.CannotCheck, Strings.FolderChoice_CannotCheck), check);
    }

    // ---- the dialog and what Use this folder writes

    [Fact]
    [Trait("Behavior", "BHV-UI-203")]
    public async Task The_dialog_names_the_game_shows_the_current_folder_and_its_problem_and_has_Use_this_folder_and_Cancel()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        var dialogs = new FakeDialogs { Answer = request => request.DismissId };
        ChangeSaveFolderFlow flow = FlowOver(engine, dialogs);

        CatalogChangeResult? result = await flow.RunAsync(engine.Catalog, Id("alpha"), "Alpha Quest", "C:/saves/alpha", "it is gone", Ct);

        Assert.Null(result);
        DialogRequest request = Assert.Single(dialogs.Requests);
        Assert.Equal(Fmt(Strings.ChangeSave_Title, "Alpha Quest"), request.Title);
        var content = Assert.IsType<ChangeSaveFolderViewModel>(request.Content);
        Assert.Equal("Alpha Quest", content.GameName);
        Assert.Equal("C:/saves/alpha", content.CurrentFolder);
        Assert.Equal("it is gone", content.Problem);
        Assert.Equal([Strings.FolderChoice_Use, Strings.Shell_Cancel], request.Buttons.Select(button => button.Text));
        Assert.True(request.Buttons[0].IsDefault);
        Assert.Same(content.Choice.UseState, request.Buttons[0].State);
        Assert.False(content.Choice.UseState.IsEnabled);
        Assert.True(request.Buttons[1].IsDismiss);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-203")]
    public async Task Use_this_folder_with_a_folder_that_is_not_checked_yet_or_refused_stores_nothing()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        var dialogs = new FakeDialogs { Answer = _ => "use" };

        CatalogChangeResult? result = await FlowOver(engine, dialogs).RunAsync(engine.Catalog, Id("alpha"), "Alpha Quest", "C:/saves/alpha", null, Ct);

        // Enter on a Use button that is off must not store a folder nobody looked at.
        Assert.Null(result);
        Assert.Empty(engine.SaveProbes);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-267")]
    public async Task The_link_opens_the_PCGamingWiki_search_for_the_game_of_the_dialog_and_changes_nothing()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        var platform = new FakePlatform();
        var dialogs = new FakeDialogs
        {
            WhileOpen = (request, _) =>
            {
                Assert.IsType<ChangeSaveFolderViewModel>(request.Content).WikiCommand.Execute(null);
                return Task.CompletedTask;
            },
            Answer = request => request.DismissId,
        };

        CatalogChangeResult? result = await FlowOver(engine, dialogs, platform).RunAsync(engine.Catalog, Id("alpha"), "Alpha Quest", "C:/saves/alpha", null, Ct);

        Assert.Null(result);
        Assert.Equal([WikiUrl.ForGame("Alpha Quest")], platform.OpenedUrls);
        Assert.Empty(engine.Saves);
    }

    // ---- over the real engine, on real folders

    private static string Forward(string path) => path.Replace('\\', '/');

    private static async Task WriteCatalogAsync(AppWorld world, string backupRoot, params (string Id, string Name, string Save)[] games)
    {
        string entries = string.Join(", ", games.Select(game => $$"""{ "id": "{{game.Id}}", "displayName": "{{game.Name}}", "saveDirTemplate": "{{Forward(game.Save)}}" }"""));
        await File.WriteAllTextAsync(world.CatalogPath, $$"""{ "backupRoot": "{{Forward(backupRoot)}}", "games": [ {{entries}} ] }""", Ct);
    }

    private static string SaveTemplateOf(WorldRig rig, string id)
    {
        using JsonDocument catalog = JsonDocument.Parse(File.ReadAllText(rig.World.CatalogPath));
        return catalog.RootElement.GetProperty("games").EnumerateArray().Single(game => game.GetProperty("id").GetString() == id).GetProperty("saveDirTemplate").GetString()!;
    }

    private static RowViewModel RowOf(WorldRig rig, string id) => rig.Shell.Rows.Find(Id(id))!;

    private static void ChooseSaveFolder(WorldRig rig, string folder) =>
        rig.Dialogs.Answer = request =>
        {
            if (request.Content is not ChangeSaveFolderViewModel content)
            {
                return request.DefaultId ?? request.DismissId;
            }

            content.Choice.Folder = folder;
            content.Choice.Settled.GetAwaiter().GetResult();
            rig.Ui.RunPending();
            return content.Choice.UseState.IsEnabled ? "use" : "cancel";
        };

    [Fact]
    [Trait("Behavior", "BHV-UI-204")]
    public async Task A_game_blocked_by_an_overlap_is_fixed_by_a_new_save_folder_and_then_backs_up_with_the_other_games_untouched()
    {
        AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"), ("beta", "Beta Run"));
        string backups = Path.Combine(world.Root, "backups");
        string newSaves = Path.Combine(world.Root, "elsewhere", "alpha");
        Directory.CreateDirectory(newSaves);
        await File.WriteAllTextAsync(Path.Combine(newSaves, "slot1.sav"), "the right saves", Ct);

        // Alpha's save folder is the backup folder itself: an overlap that blocks it and nothing else.
        await WriteCatalogAsync(world, backups, ("alpha", "Alpha Quest", backups), ("beta", "Beta Run", world.SaveFolder("beta")));
        using WorldRig rig = await WorldRig.OpenAsync(world);
        await rig.IdleAsync();
        Assert.Equal(GameStateKind.Attention, RowOf(rig, "alpha").State.Kind);
        Assert.Equal(GameStateReason.Overlap, RowOf(rig, "alpha").State.Reason);
        string betaBefore = SaveTemplateOf(rig, "beta");
        ChooseSaveFolder(rig, newSaves);

        rig.Shell.ChangeSaveFolderCommand.Execute(RowOf(rig, "alpha"));
        await rig.Shell.FlowTask.WaitAsync(Timeout, Ct);
        await rig.UntilAsync(() => RowOf(rig, "alpha").State.Kind != GameStateKind.Attention && rig.Engine.Queue.Current.Phase == QueuePhase.Idle);

        Assert.Equal(Forward(newSaves), SaveTemplateOf(rig, "alpha"));
        Assert.Equal(betaBefore, SaveTemplateOf(rig, "beta"));
        Assert.Equal(2, rig.Shell.Rows.Rows.Count);
        Assert.Equal("Alpha Quest", RowOf(rig, "alpha").Name);

        rig.Shell.Rows.SelectedRow = RowOf(rig, "alpha");
        Assert.True(rig.Shell.BackUpCommand.CanExecute(null));
        rig.Shell.BackUpCommand.Execute(null);
        await rig.Shell.FlowTask.WaitAsync(Timeout, Ct);
        await rig.IdleAsync();
        Assert.Single(Directory.GetFiles(Path.Combine(backups, "alpha"), "*.zip"));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-204")]
    public async Task Cancel_writes_nothing_and_a_folder_that_overlaps_the_backup_folder_cannot_be_used()
    {
        AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        string backups = Path.Combine(world.Root, "backups");
        await WriteCatalogAsync(world, backups, ("alpha", "Alpha Quest", backups));
        using WorldRig rig = await WorldRig.OpenAsync(world);
        await rig.IdleAsync();
        byte[] before = rig.CatalogBytes;

        ChooseSaveFolder(rig, Path.Combine(backups, "alpha-saves"));
        rig.Shell.ChangeSaveFolderCommand.Execute(RowOf(rig, "alpha"));
        await rig.Shell.FlowTask.WaitAsync(Timeout, Ct);
        rig.Dialogs.Answer = request => request.DismissId;
        rig.Shell.ChangeSaveFolderCommand.Execute(RowOf(rig, "alpha"));
        await rig.Shell.FlowTask.WaitAsync(Timeout, Ct);
        await rig.IdleAsync();

        // The first dialog got a folder inside the backup folder: the Use button stayed off, so the answer was cancel.
        Assert.Equal(2, rig.Dialogs.Requests.Count);
        Assert.Equal(before, rig.CatalogBytes);
        Assert.Equal(GameStateKind.Attention, RowOf(rig, "alpha").State.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-204")]
    public async Task Change_save_folder_is_off_while_an_operation_runs_and_on_when_the_queue_is_idle()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        FakeEngine.Gate gate = engine.Hold();
        var ui = new ManualDispatcher();
        using ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json");
        await shell.LoadAsync(Ct);
        ui.RunPending();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        RowViewModel row = shell.Rows.Rows.Single();
        Assert.True(shell.ChangeSaveFolderCommand.CanExecute(row));
        Assert.False(shell.ChangeSaveFolderCommand.CanExecute(null));

        shell.Rows.SelectedRow = row;
        shell.BackUpCommand.Execute(null);
        await gate.Entered.Task.WaitAsync(Timeout, Ct);
        ui.RunPending();
        Assert.False(shell.ChangeSaveFolderCommand.CanExecute(row));

        gate.Release();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        Assert.True(shell.ChangeSaveFolderCommand.CanExecute(row));
    }

    // ---- the engine's look at a save folder, on real folders

    [Fact]
    [Trait("Behavior", "BHV-UI-203")]
    public async Task The_real_engine_counts_the_files_of_a_folder_and_tells_missing_from_found_and_overlap_from_neither()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"), ("beta", "Beta Run"));
        var engine = new ShellEngine(world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(world.CatalogPath, Ct);
        string folder = Path.Combine(world.Root, "candidate");
        Directory.CreateDirectory(Path.Combine(folder, "sub"));
        await File.WriteAllTextAsync(Path.Combine(folder, "a.sav"), "12345", Ct);
        await File.WriteAllTextAsync(Path.Combine(folder, "sub", "b.sav"), "123", Ct);

        SaveFolderProbe found = await engine.ProbeSaveFolderAsync(load, Id("alpha"), folder, Ct);
        SaveFolderProbe missing = await engine.ProbeSaveFolderAsync(load, Id("alpha"), Path.Combine(world.Root, "nothing"), Ct);
        SaveFolderProbe holds = await engine.ProbeSaveFolderAsync(load, Id("alpha"), world.Root, Ct);
        SaveFolderProbe inside = await engine.ProbeSaveFolderAsync(load, Id("alpha"), Path.Combine(world.BackupRoot, "beta"), Ct);
        SaveFolderProbe nonsense = await engine.ProbeSaveFolderAsync(load, Id("alpha"), "   ", Ct);

        Assert.Equal(SaveFolderKind.Found, found.Kind);
        Assert.Equal(2, found.FileCount);
        Assert.Equal(8, found.TotalBytes);
        Assert.Null(found.Overlap);
        Assert.False(found.CannotCheck);
        Assert.Equal(SaveFolderKind.Missing, missing.Kind);
        Assert.Equal(OverlapRelation.SaveFolderContainsBackup, holds.Overlap?.Relation);
        Assert.Equal(OverlapRelation.SaveFolderInsideBackup, inside.Overlap?.Relation);
        Assert.NotNull(inside.BackupFolder);
        Assert.Null(nonsense.Resolved);
        Assert.Equal(Forward(folder), engine.ToSaveTemplate(found.Resolved!));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-313")]
    public async Task A_whole_folder_of_Windows_is_usable_with_a_warning_and_a_folder_in_it_without_one()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        var engine = new ShellEngine(world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(world.CatalogPath, Ct);
        string documents = Path.Combine(world.Root, "profile", "Documents");
        Directory.CreateDirectory(Path.Combine(documents, "Game"));
        ChangeSaveFolderFlow flow = FlowOver(engine);

        FolderCheck whole = await flow.CheckAsync(load, Id("alpha"), "%DOCUMENTS%", Ct);
        FolderCheck around = await flow.CheckAsync(load, Id("alpha"), "%USERPROFILE%", Ct);
        FolderCheck game = await flow.CheckAsync(load, Id("alpha"), "%DOCUMENTS%/Game", Ct);

        Assert.All([whole, around], check =>
        {
            Assert.Equal(FolderCheckKind.UsableWithWarning, check.Kind);
            Assert.Equal(string.Join(Environment.NewLine, Strings.SaveFolder_FoundEmpty, Strings.SaveFolder_WholeFolder), check.Text);
        });
        Assert.Equal(FolderCheckKind.Usable, game.Kind);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-315")]
    public async Task A_file_and_an_unknown_variable_and_a_drive_with_no_separator_are_refused_with_the_reason()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        var engine = new ShellEngine(world.Engine);
        CatalogLoad load = await engine.LoadCatalogAsync(world.CatalogPath, Ct);
        ChangeSaveFolderFlow flow = FlowOver(engine);
        var backup = new BackupFolderChooser(engine, new FakePlatform(), new FakeDialogs(), new InlineDispatcher());

        FolderCheck file = await flow.CheckAsync(load, Id("alpha"), Path.Combine(world.SaveFolder("alpha"), "slot1.sav"), Ct);
        FolderCheck variable = await flow.CheckAsync(load, Id("alpha"), Path.Combine(world.Root, "%mods%"), Ct);
        FolderCheck backupVariable = await backup.CheckAsync(load, Path.Combine(world.Root, "%mods%"), Ct);
        FolderCheck relative = await flow.CheckAsync(load, Id("alpha"), Environment.CurrentDirectory[..2] + "saves", Ct);

        Assert.Equal(new FolderCheck(FolderCheckKind.Invalid, Strings.SaveFolder_IsFile), file);
        Assert.Equal(new FolderCheck(FolderCheckKind.Invalid, Fmt(Strings.FolderChoice_Variable, "%mods%")), variable);
        Assert.Equal(variable, backupVariable);
        Assert.Equal(new FolderCheck(FolderCheckKind.Invalid, Strings.FolderChoice_Invalid), relative);
    }

    [Theory]
    [InlineData("\"D:\\Saves\\Alpha\"", "D:\\Saves\\Alpha")]
    [InlineData(" \"D:/Saves\" ", "D:/Saves")]
    [InlineData("\"", "\"")]
    [InlineData("\"\"", "\"\"")]
    [Trait("Behavior", "BHV-UI-315")]
    public async Task A_path_pasted_in_quotes_loses_them(string pasted, string field)
    {
        List<string> asked = [];
        var choice = new FolderChoiceViewModel(
            (text, _) =>
            {
                asked.Add(text);
                return Task.FromResult(new FolderCheck(FolderCheckKind.Usable, "ok"));
            },
            _ => Task.FromResult<string?>(null),
            new InlineDispatcher());

        choice.Folder = pasted;
        await choice.Settled;

        Assert.Equal(field, choice.Folder);
        Assert.Equal([field], asked);
    }

    private sealed class InlineDispatcher : IUiDispatcher
    {
        public void Post(Action action) => action();
    }
}
