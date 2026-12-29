using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;
using Wpf.Ui.Appearance;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-13: the rules of the Add a game dialog. It refuses what the writer would refuse before the player presses Add game: a name that
/// gives no free id and a save folder that cannot be used. Whatever ends without an Add game that is on writes nothing.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class AddGameFlowTests(StaHost host)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static ShellViewModel FlowOver(IShellEngine engine, IShellDialogs dialogs, FakePlatform? platform = null) =>
        ShellRig.Create(engine, new InlineDispatcher(), TimeProvider.System, "C:/fake/games.json", platform, dialogs: dialogs);

    // Opens the dialog, fills the two fields while it is open, waits for the folder check, lets the test look, and presses a button.
    private static async Task<AddGameViewModel> AskAsync(
        FakeEngine engine, string name, string folder, string press = "add", Func<AddGameViewModel, Task>? look = null)
    {
        var dialogs = new FakeDialogs();
        using ShellViewModel shell = FlowOver(engine, dialogs);
        return await AskAsync(engine, shell, dialogs, name, folder, press, look);
    }

    private static async Task<AddGameViewModel> AskAsync(
        FakeEngine engine, ShellViewModel shell, FakeDialogs dialogs, string name, string folder, string press = "add", Func<AddGameViewModel, Task>? look = null)
    {
        AddGameViewModel? content = null;
        dialogs.WhileOpen = async (request, _) =>
        {
            if (request.Content is not AddGameViewModel open)
            {
                return;
            }

            content = open;
            open.Name = name;
            open.Choice.Folder = folder;
            await open.Choice.Settled;
            if (look is not null)
            {
                await look(open);
            }
        };
        dialogs.Answer = request => request.Content is AddGameViewModel ? press : request.DismissId;
        await shell.AddGame.RunAsync(engine.Catalog, null, Ct).WaitAsync(Timeout, Ct);
        return Assert.IsType<AddGameViewModel>(content);
    }

    private static SaveFolderProbe Probed(string text, SaveFolderKind kind = SaveFolderKind.Found, FolderOverlap? overlap = null, bool cannotCheck = false) =>
        new(text, kind, 4, 3_400_000, overlap, overlap is null ? null : "D:/Backups", cannotCheck);

    private static string FoundFourFiles() =>
        Fmt(Strings.SaveFolder_FoundMany, SizeFormat.Count(4, CultureInfo.CurrentCulture), SizeFormat.Describe(3_400_000, CultureInfo.CurrentCulture));

    // ---- the name and the id

    [Theory]
    [InlineData("", null, false)]
    [InlineData("   ", null, false)]
    [InlineData("!!!", "AddGame_Unusable", false)]
    [InlineData("CON", "AddGame_Unusable", false)]
    [InlineData("Alpha Quest", "AddGame_Similar", false)]
    [InlineData("ALPHA quest", "AddGame_Similar", false)]
    [InlineData("  alpha   quest! ", "AddGame_Similar", false)]
    [InlineData("Beta Quest", null, true)]
    [Trait("Behavior", "BHV-UI-255")]
    public async Task A_name_says_why_it_cannot_be_used_and_only_a_name_with_a_free_id_turns_Add_game_on(string name, string? message, bool on)
    {
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"));

        AddGameViewModel content = await AskAsync(engine, name, "D:/Saves/Beta", press: "cancel");

        Assert.Equal(message is null ? null : Strings.ResourceManager.GetString(message, Strings.Culture), content.IdMessage);
        Assert.Equal(on, content.AddState.IsEnabled);
        Assert.Empty(engine.Saves);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-255")]
    public async Task The_message_goes_as_soon_as_the_name_gives_a_free_id()
    {
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"));

        await AskAsync(engine, "Alpha Quest", "D:/Saves/Beta", press: "cancel", look: content =>
        {
            Assert.Equal(Strings.AddGame_Similar, content.IdMessage);
            content.Name = "Alpha Quest 2";
            Assert.Null(content.IdMessage);
            Assert.True(content.AddState.IsEnabled);
            content.Name = string.Empty;
            Assert.Null(content.IdMessage);
            Assert.False(content.AddState.IsEnabled);
            return Task.CompletedTask;
        });

        Assert.Empty(engine.Saves);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-255")]
    public async Task The_same_game_added_a_second_time_is_refused_and_no_second_entry_is_written()
    {
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"));
        var dialogs = new FakeDialogs();
        using ShellViewModel shell = FlowOver(engine, dialogs);
        await AskAsync(engine, shell, dialogs, "Beta Quest", "D:/Saves/Beta");

        AddGameViewModel again = await AskAsync(engine, shell, dialogs, "beta QUEST", "D:/Saves/Beta");

        Assert.Equal(Strings.AddGame_Similar, again.IdMessage);
        Assert.False(again.AddState.IsEnabled);
        Assert.Single(engine.Saves);
        Assert.Single(engine.Catalog.Data.Games, game => game.Id == "beta-quest");
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-255")]
    [Trait("Behavior", "BHV-UI-308")]
    public async Task The_dialog_shows_why_a_name_is_taken_and_Enter_and_Esc_then_write_nothing()
    {
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"));
        host.Binding.Clear();

        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            rig.Shell.AddGame.Command.Execute(null);
            await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any());
            ShellDialog dialog = Visuals.All(rig.Window).OfType<ShellDialog>().Single();
            var content = Assert.IsType<AddGameViewModel>(((DialogRequest)dialog.DataContext).Content);
            TextBox name = Visuals.Get<TextBox>(dialog, "AddGameName");
            name.Text = "Alpha Quest";
            Visuals.Get<TextBox>(dialog, "FolderBox").Text = "D:/Saves/Beta";
            await content.Choice.Settled;
            await rig.UntilAsync(() => content.Choice.StatusTone != BandTone.Mute);

            TextBlock message = Visuals.Get<TextBlock>(dialog, "AddGameIdMessage");
            Assert.True(message.IsVisible);
            Assert.Equal(Strings.AddGame_Similar, message.Text);
            Assert.Same(Application.Current.FindResource("SavegameBunkerBadBrush"), message.Foreground);
            Assert.True(Visuals.HasErrorIconBeside(message), "The refusal of the name has no error icon.");

            // The first Enter closes the suggestion list, the second is the one for the button.
            Press(name, Key.Enter);
            Press(name, Key.Enter);
            await rig.SettleAsync();
            Assert.False(rig.Shell.FlowTask.IsCompleted, "Enter closed a dialog whose Add game is off.");

            Press(name, Key.Escape);
            await rig.UntilAsync(() => rig.Shell.FlowTask.IsCompleted);
            Assert.Empty(host.Binding.Errors);
        });

        Assert.Empty(engine.Saves);
    }

    private static void Press(FrameworkElement target, Key key)
    {
        PresentationSource source = PresentationSource.FromVisual(target)!;
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent, Source = target });
    }

    // ---- the save folder

    [Fact]
    [Trait("Behavior", "BHV-UI-256")]
    public async Task A_folder_with_files_says_how_many_and_how_big_and_Add_game_stores_it()
    {
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"));

        AddGameViewModel content = await AskAsync(engine, "Beta Quest", "D:/Saves/Beta", look: open =>
        {
            Assert.Equal(FoundFourFiles(), open.Choice.StatusText);
            Assert.True(open.AddState.IsEnabled);
            return Task.CompletedTask;
        });

        Assert.Null(content.IdMessage);
        Assert.Equal(["new-game:D:/Saves/Beta"], engine.SaveProbes);
        CatalogEdit edit = Assert.Single(engine.Saves);
        Assert.Equal(new CatalogEdit(CatalogEditKind.AddGame, "Beta Quest", 1), edit);
        Assert.Equal("D:/Saves/Beta", engine.Catalog.Data.Games.Single(game => game.Id == "beta-quest").SaveDirTemplate);
    }

    [Theory]
    [InlineData(OverlapRelation.SaveFolderContainsBackup, ErrorCode.LayoutSaveFolderContainsBackup)]
    [InlineData(OverlapRelation.SaveFolderInsideBackup, ErrorCode.LayoutSaveFolderInsideBackup)]
    [Trait("Behavior", "BHV-UI-256")]
    public async Task A_folder_that_overlaps_the_backup_folder_names_it_and_keeps_Add_game_off(OverlapRelation relation, ErrorCode code)
    {
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"))
        {
            SaveProbe = (_, text, _) => Task.FromResult(Probed(text, overlap: new FolderOverlap("Beta Quest", relation))),
        };

        AddGameViewModel content = await AskAsync(engine, "Beta Quest", "D:/Saves");

        Assert.Equal(Messages.Describe(OperationError.Of(code, "D:/Backups")), content.Choice.StatusText);
        Assert.False(content.AddState.IsEnabled);
        Assert.Empty(engine.Saves);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("cannot check")]
    [InlineData("probe fails")]
    [Trait("Behavior", "BHV-UI-256")]
    public async Task A_folder_that_is_not_there_or_could_not_be_checked_keeps_Add_game_off(string folder)
    {
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"))
        {
            SaveProbe = (_, text, _) => folder switch
            {
                "missing" => Task.FromResult(Probed(text, SaveFolderKind.Missing)),
                "cannot check" => Task.FromResult(Probed(text, cannotCheck: true)),
                _ => throw new IOException("share is gone"),
            },
        };

        AddGameViewModel content = await AskAsync(engine, "Beta Quest", "D:/Saves/Beta");

        Assert.Equal(folder == "missing" ? Strings.SaveFolder_Missing : Strings.FolderChoice_CannotCheck, content.Choice.StatusText);
        Assert.False(content.AddState.IsEnabled);
        Assert.Empty(engine.Saves);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-256")]
    public async Task The_answer_for_an_earlier_folder_never_shows_for_a_later_one()
    {
        var first = new TaskCompletionSource<SaveFolderProbe>(TaskCreationOptions.RunContinuationsAsynchronously);
        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"))
        {
            SaveProbe = (_, text, _) =>
            {
                if (text != "D:/Saves/Old")
                {
                    return Task.FromResult(Probed(text));
                }

                asked.TrySetResult();
                return first.Task;
            },
        };
        var dialogs = new FakeDialogs
        {
            WhileOpen = async (request, _) =>
            {
                var content = (AddGameViewModel)request.Content!;
                content.Name = "Beta Quest";
                content.Choice.Folder = "D:/Saves/Old";
                Task old = content.Choice.Settled;
                await asked.Task;
                content.Choice.Folder = "D:/Saves/New";
                await content.Choice.Settled;

                // The old folder answers last, and says it is not there.
                first.SetResult(Probed("D:/Saves/Old", SaveFolderKind.Missing));
                await old;

                Assert.Equal(FoundFourFiles(), content.Choice.StatusText);
                Assert.True(content.AddState.IsEnabled);
            },
            Answer = request => request.DismissId,
        };
        using ShellViewModel shell = FlowOver(engine, dialogs);

        await shell.AddGame.RunAsync(engine.Catalog, null, Ct).WaitAsync(Timeout, Ct);

        Assert.Empty(engine.Saves);
    }

    // The volume is the player's choice: no remark and no refusal, wherever the folder is.
    [Theory]
    [InlineData("C:/fake/elsewhere")]
    [InlineData("E:/Saves/Beta")]
    [InlineData("//server/share/saves")]
    [Trait("Behavior", "BHV-UI-256")]
    public async Task A_folder_on_the_backup_volume_a_removable_drive_or_a_share_gets_no_remark(string folder)
    {
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"));

        AddGameViewModel content = await AskAsync(engine, "Beta Quest", folder, look: open =>
        {
            Assert.Equal(FoundFourFiles(), open.Choice.StatusText);
            Assert.Equal(BandTone.Ok, open.Choice.StatusTone);
            return Task.CompletedTask;
        });

        Assert.True(content.AddState.IsEnabled);
        Assert.Equal(folder, engine.Catalog.Data.Games.Single(game => game.Id == "beta-quest").SaveDirTemplate);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-256")]
    [Trait("Behavior", "BHV-UI-329")]
    public async Task Browse_puts_the_picked_folder_into_the_field_where_it_is_checked()
    {
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"));
        var dialogs = new FakeDialogs
        {
            WhileOpen = async (request, _) =>
            {
                var content = (AddGameViewModel)request.Content!;
                await content.Choice.BrowseCommand.ExecuteAsync(null);
                await content.Choice.Settled;
                Assert.Equal("D:/Picked", content.Choice.Folder);
                Assert.Equal(FoundFourFiles(), content.Choice.StatusText);
            },
            Answer = request => request.DismissId,
        };
        var platform = new FakePlatform { PickedFolder = "D:/Picked", SuggestedStart = "E:/" };
        using ShellViewModel shell = FlowOver(engine, dialogs, platform);

        await shell.AddGame.RunAsync(engine.Catalog, null, Ct).WaitAsync(Timeout, Ct);

        // The drive that suits a backup folder is no place to look for saves (BHV-UI-329).
        Assert.Equal([null], platform.PickerStarts);
        Assert.Equal(["new-game:D:/Picked"], engine.SaveProbes);
        Assert.Empty(engine.Saves);
    }

    // ---- over the real engine: the games list on disk

    // Fills the dialog of the shell's Add game command and presses a button; the check of the folder has answered by then.
    private static void FillAddGame(WorldRig rig, string name, string folder, string press = "add", Action? whileOpen = null) =>
        rig.Dialogs.Answer = request =>
        {
            if (request.Content is not AddGameViewModel content)
            {
                return request.DismissId;
            }

            content.Name = name;
            content.Choice.Folder = folder;
            content.Choice.Settled.GetAwaiter().GetResult();
            rig.Ui.RunPending();
            whileOpen?.Invoke();
            return press;
        };

    private static async Task RunCommandAsync(WorldRig rig)
    {
        rig.Shell.AddGame.Command.Execute(null);
        await rig.Shell.FlowTask.WaitAsync(Timeout, Ct);
        await rig.IdleAsync();
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-254")]
    public async Task Cancel_and_an_Add_game_that_is_off_leave_the_bytes_of_the_games_list_as_they_were()
    {
        using WorldRig rig = await WorldRig.OpenAsync(AppWorld.Create(("alpha", "Alpha Quest")));
        string folder = Path.Combine(rig.World.Root, "beta-saves");
        Directory.CreateDirectory(folder);
        byte[] before = rig.CatalogBytes;

        FillAddGame(rig, "Beta Quest", folder, press: "cancel");
        await RunCommandAsync(rig);
        FillAddGame(rig, "Beta Quest", Path.Combine(rig.World.Root, "nothing"));
        await RunCommandAsync(rig);

        Assert.Equal(2, rig.Dialogs.Requests.Count);
        Assert.Equal(before, rig.CatalogBytes);
        Assert.Single(rig.Shell.Rows.Rows);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-254")]
    public async Task A_name_the_list_gained_while_the_dialog_was_open_is_not_added_and_says_so()
    {
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"));
        var dialogs = new FakeDialogs();
        using ShellViewModel shell = FlowOver(engine, dialogs);

        await AskAsync(engine, shell, dialogs, "Beta Quest", "D:/Saves/Beta", look: async _ =>
        {
            CatalogData data = engine.Catalog.Data;
            await engine.SaveCatalogAsync(
                data with { Games = [.. data.Games, new CatalogGame("beta-quest", "Beta of the file", "D:/Other/Beta")] },
                new CatalogEdit(CatalogEditKind.AddGame, null, 1),
                Ct);
            engine.Saves.Clear();
        });

        Assert.Empty(engine.Saves);
        Assert.Equal("Beta of the file", engine.Catalog.Data.Games[1].DisplayName);
        Assert.Equal(Strings.Dialog_CatalogNotSaved_Title, dialogs.Requests[^1].Title);
        Assert.Equal([Strings.AddGame_Similar], dialogs.Requests[^1].Body);
        Assert.Equal(string.Empty, shell.Snackbar.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-254")]
    public async Task A_games_list_changed_outside_while_the_dialog_is_open_is_not_overwritten_and_asks_to_add_the_game_again()
    {
        using WorldRig rig = await WorldRig.OpenAsync(AppWorld.Create(("alpha", "Alpha Quest")));
        string folder = Path.Combine(rig.World.Root, "beta-saves");
        Directory.CreateDirectory(folder);
        string outside = (await File.ReadAllTextAsync(rig.World.CatalogPath, Ct)).Replace("Alpha Quest", "Alpha Quest II", StringComparison.Ordinal);
        FillAddGame(rig, "Beta Quest", folder, whileOpen: () => File.WriteAllText(rig.World.CatalogPath, outside));

        await RunCommandAsync(rig);

        DialogRequest refusal = rig.Dialogs.Requests[^1];
        Assert.Equal(Strings.Dialog_ChangedOutside_Title, refusal.Title);
        Assert.EndsWith(CatalogChanges.Again(new CatalogEdit(CatalogEditKind.AddGame, "Beta Quest", 1)), Assert.Single(refusal.Body), StringComparison.Ordinal);
        Assert.Equal(outside, await File.ReadAllTextAsync(rig.World.CatalogPath, Ct));
        using JsonDocument written = JsonDocument.Parse(outside);
        Assert.Single(written.RootElement.GetProperty("games").EnumerateArray());
        Assert.Equal("Alpha Quest II", Assert.Single(rig.Shell.Rows.Rows).Name);
    }

    // ---- the known-games suggestions

    private const string Witcher3 = "the-witcher-3-wild-hunt";

    private const string Witcher2 = "the-witcher-2-assassins-of-kings";

    private static KnownGamePlace Place(string id, string? path, bool exists) =>
        new(KnownGamesCatalog.All.Single(game => game.Id == id), path, exists);

    // The Witcher 3 is on this PC, The Witcher 2 has not saved yet, and The Witcher is in the list under its table id.
    private static FakeEngine WithKnownPlaces() => new(("alpha-quest", "Alpha Quest"), ("the-witcher", "My Witcher"))
    {
        KnownPlaces = [Place(Witcher3, "D:/KG/Witcher3", true), Place(Witcher2, "D:/KG/Witcher2", false), Place("the-witcher", "D:/KG/Witcher1", true)],
    };

    private static SuggestionRow Row(AddGameViewModel content, string gameId) => Assert.Single(content.Suggestions, row => row.Game.Id == gameId);

    // Waits for the probe of this PC, types the name and takes the suggestion.
    private static async Task TakeAsync(AddGameViewModel content, string name, string gameId)
    {
        await content.Probing;
        content.Name = name;
        content.Take(Row(content, gameId));
        await content.Choice.Settled;
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-259")]
    public async Task Typing_a_name_lists_what_is_on_this_PC_first_then_what_starts_with_it_then_the_rest()
    {
        FakeEngine engine = WithKnownPlaces();

        await AskAsync(engine, string.Empty, string.Empty, press: "cancel", look: async content =>
        {
            await content.Probing;
            Assert.False(content.IsSuggestionListOpen);

            content.Name = "witcher";

            Assert.True(content.IsSuggestionListOpen);
            Assert.Equal(
                ["The Witcher", "The Witcher 3: Wild Hunt", "The Witcher 2: Assassins of Kings", "Gwent: The Witcher Card Game", "Thronebreaker: The Witcher Tales"],
                content.Suggestions.Select(row => row.Name));
            Assert.Equal(Fmt(Strings.AddGame_FolderFound, "D:/KG/Witcher3"), Row(content, Witcher3).PathLine);
            Assert.Equal(Fmt(Strings.AddGame_NoFolderYet, "D:/KG/Witcher2"), Row(content, Witcher2).PathLine);
            Assert.Equal("D:/KG/Witcher2", Row(content, Witcher2).Path);
            Assert.Null(Row(content, "gwent-the-witcher-card-game").PathLine);
            Assert.True(Row(content, "the-witcher").InYourList);
            Assert.False(Row(content, "the-witcher").CanTake);
            Assert.False(Row(content, Witcher3).InYourList);
            Assert.Null(content.MoreText);
            Assert.Null(content.NoMatchText);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-259")]
    public async Task The_list_says_how_many_more_there_are_names_an_alias_and_says_when_nothing_matches()
    {
        FakeEngine engine = WithKnownPlaces();

        await AskAsync(engine, string.Empty, string.Empty, press: "cancel", look: async content =>
        {
            await content.Probing;

            content.Name = "witch";
            Assert.Equal(8, content.Suggestions.Count);
            Assert.Equal(Fmt(Strings.AddGame_MoreMatches, 8, 9), content.MoreText);

            content.Name = "tw3";
            Assert.Equal(Fmt(Strings.AddGame_AlsoKnownAs, "TW3"), Row(content, Witcher3).AliasLine);
            Assert.Null(content.MoreText);

            content.Name = "zzqx";
            Assert.Empty(content.Suggestions);
            Assert.Equal(Strings.AddGame_NoMatch, content.NoMatchText);
            Assert.True(content.IsSuggestionListOpen);

            content.Name = "   ";
            Assert.False(content.IsSuggestionListOpen);
            Assert.Null(content.NoMatchText);
        });
    }

    [Theory]
    [InlineData("C:/FAKE/Saves/Alpha-Quest", "")]
    [InlineData("C:/FAKE/Saves/Alpha-Quest/", "")]
    [InlineData("C:/FAKE/Saves/Alpha-Quest", "/")]
    [Trait("Behavior", "BHV-UI-259")]
    public async Task A_game_of_the_list_is_also_known_by_its_save_folder(string found, string endInList)
    {
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"))
        {
            KnownPlaces = [Place(Witcher3, found, true)],
        };
        CatalogGame listed = engine.Catalog.Data.Games[0];
        await engine.SaveCatalogAsync(
            engine.Catalog.Data with { Games = [listed with { SaveDirTemplate = listed.SaveDirTemplate + endInList }] },
            new CatalogEdit(CatalogEditKind.ChangeSaveFolder, null, 1),
            Ct);

        await AskAsync(engine, string.Empty, string.Empty, press: "cancel", look: async content =>
        {
            await content.Probing;
            content.Name = "witcher 3";

            Assert.True(Row(content, Witcher3).InYourList);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-259")]
    public async Task This_PC_is_asked_once_per_dialog_off_the_UI_thread_and_the_list_ranks_without_it_until_then()
    {
        FakeEngine engine = WithKnownPlaces();
        engine.KnownPlacesHeld = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int ui = 0;

        await host.InvokeAsync(async () =>
        {
            ui = Environment.CurrentManagedThreadId;
            await AskAsync(engine, string.Empty, string.Empty, press: "cancel", look: async content =>
            {
                content.Name = "witcher";
                Assert.Equal("The Witcher", content.Suggestions[0].Name);
                Assert.Equal("The Witcher 2: Assassins of Kings", content.Suggestions[1].Name);
                Assert.All(content.Suggestions, row => Assert.Null(row.PathLine));

                engine.KnownPlacesHeld.SetResult();
                await content.Probing;
                content.Name = "witche";
                content.Name = "witcher";

                Assert.Equal("The Witcher 3: Wild Hunt", content.Suggestions[1].Name);
            });
        });

        Assert.NotEqual(ui, Assert.Single(engine.KnownProbeThreads));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-260")]
    public async Task Taking_a_suggestion_fills_name_folder_and_the_id_of_the_table_and_Add_game_stores_them()
    {
        FakeEngine engine = WithKnownPlaces();

        AddGameViewModel content = await AskAsync(engine, string.Empty, string.Empty, look: async open =>
        {
            await TakeAsync(open, "witcher", Witcher3);
            Assert.Equal("The Witcher 3: Wild Hunt", open.Name);
            Assert.Equal("D:/KG/Witcher3", open.Choice.Folder);
            Assert.Equal(Witcher3, open.Id);
            Assert.False(open.IsSuggestionListOpen);
            Assert.True(open.AddState.IsEnabled);
        });

        CatalogGame added = engine.Catalog.Data.Games.Single(game => game.Id == Witcher3);
        Assert.Equal("The Witcher 3: Wild Hunt", added.DisplayName);
        Assert.Equal("D:/KG/Witcher3", added.SaveDirTemplate);
        Assert.Single(engine.Saves);
        Assert.Equal(content.Name, added.DisplayName);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-260")]
    public async Task An_edited_name_derives_the_id_again()
    {
        FakeEngine engine = WithKnownPlaces();

        await AskAsync(engine, string.Empty, string.Empty, look: async open =>
        {
            await TakeAsync(open, "witcher", Witcher3);
            open.Name = "My Wild Hunt";

            Assert.Equal("my-wild-hunt", open.Id);
            Assert.Equal("D:/KG/Witcher3", open.Choice.Folder);
        });

        Assert.Equal("My Wild Hunt", engine.Catalog.Data.Games.Single(game => game.Id == "my-wild-hunt").DisplayName);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-260")]
    public async Task A_game_in_the_list_cannot_be_taken()
    {
        FakeEngine engine = WithKnownPlaces();

        await AskAsync(engine, string.Empty, string.Empty, press: "cancel", look: async content =>
        {
            await content.Probing;
            content.Name = "witcher";

            content.Take(Row(content, "the-witcher"));

            Assert.Equal("witcher", content.Name);
            Assert.Equal(string.Empty, content.Choice.Folder);
            Assert.True(content.IsSuggestionListOpen);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-260")]
    public async Task A_typed_folder_stays_and_a_suggested_one_is_replaced_by_the_next_suggestion()
    {
        FakeEngine engine = WithKnownPlaces();

        await AskAsync(engine, string.Empty, string.Empty, press: "cancel", look: async content =>
        {
            await content.Probing;
            content.Choice.Folder = "D:/Mine";

            await TakeAsync(content, "witcher", Witcher3);
            Assert.Equal("D:/Mine", content.Choice.Folder);
            Assert.Equal(Witcher3, content.Id);

            content.Choice.Folder = string.Empty;
            await TakeAsync(content, "witcher", Witcher2);
            Assert.Equal("D:/KG/Witcher2", content.Choice.Folder);
            await TakeAsync(content, "witcher", Witcher3);
            Assert.Equal("D:/KG/Witcher3", content.Choice.Folder);

            // The next game has no folder that can be worked out here: the folder of the one before does not stay under its name.
            await TakeAsync(content, "gwent", "gwent-the-witcher-card-game");
            Assert.Equal(string.Empty, content.Choice.Folder);
        });
    }

    // A folder that cannot be used is worth nothing to the player; one that could not be checked may be right.
    [Theory]
    [Trait("Behavior", "BHV-UI-260")]
    [InlineData("missing", "D:/KG/Witcher3")]
    [InlineData("overlap", "D:/KG/Witcher3")]
    [InlineData("cannot check", "D:/Mine")]
    public async Task A_picked_suggestion_replaces_a_typed_folder_only_when_that_folder_was_refused(string state, string expected)
    {
        FakeEngine engine = WithKnownPlaces();
        engine.SaveProbe = (_, text, _) => Task.FromResult(text != "D:/Mine" ? Probed(text) : state switch
        {
            "missing" => Probed(text, SaveFolderKind.Missing),
            "overlap" => Probed(text, overlap: new FolderOverlap("Beta Quest", OverlapRelation.SaveFolderContainsBackup)),
            _ => Probed(text, cannotCheck: true),
        });

        await AskAsync(engine, string.Empty, string.Empty, press: "cancel", look: async content =>
        {
            content.Choice.Folder = "D:/Mine";
            await content.Choice.Settled;

            await TakeAsync(content, "witcher", Witcher3);

            Assert.Equal(expected, content.Choice.Folder);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-260")]
    public async Task An_exact_name_or_alias_typed_by_hand_counts_as_taken_and_leaves_the_typed_text()
    {
        FakeEngine engine = WithKnownPlaces();

        await AskAsync(engine, string.Empty, string.Empty, press: "cancel", look: async content =>
        {
            await content.Probing;

            content.Name = "tw3";

            Assert.Equal("tw3", content.Name);
            Assert.Equal("D:/KG/Witcher3", content.Choice.Folder);
            Assert.Equal(Witcher3, content.Id);

            content.Name = "tw3x";
            Assert.Equal("tw3x", content.Id);
            Assert.Equal(string.Empty, content.Choice.Folder);

            content.Choice.Folder = "D:/Mine";
            content.Name = "The Witcher 2: Assassins of Kings";
            Assert.Equal("D:/Mine", content.Choice.Folder);
            Assert.Equal(Witcher2, content.Id);

            // The id of the table is taken, so the game cannot be added a second time under another spelling.
            content.Name = "The Witcher";
            Assert.Equal(Strings.AddGame_Similar, content.IdMessage);
            Assert.False(content.AddState.IsEnabled);
        });
    }

    // "The Witcher" is on the way to "The Witcher Fan Remake": the folder of the first must not stay under the name of the second.
    [Fact]
    [Trait("Behavior", "BHV-UI-260")]
    public async Task Typing_past_the_name_of_a_known_game_does_not_leave_its_folder()
    {
        FakeEngine engine = WithKnownPlaces();
        const string typed = "The Witcher Fan Remake";

        await AskAsync(engine, string.Empty, string.Empty, look: async content =>
        {
            await content.Probing;
            bool filled = false;
            for (int length = 1; length <= typed.Length; length++)
            {
                content.Name = typed[..length];
                filled |= content.Choice.Folder == "D:/KG/Witcher1";
            }

            await content.Choice.Settled;
            Assert.True(filled);
            Assert.Equal(string.Empty, content.Choice.Folder);
            Assert.False(content.AddState.IsEnabled);
        });

        Assert.Empty(engine.Saves);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-UI-260")]
    public async Task An_exact_name_of_a_game_listed_under_another_id_fills_no_folder_also_when_this_PC_answers_later(bool late)
    {
        var engine = new FakeEngine(("my-witcher", "Wild Hunt GOTY")) { KnownPlaces = [Place(Witcher3, "C:/fake/saves/my-witcher", true)] };
        if (late)
        {
            engine.KnownPlacesHeld = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        await AskAsync(engine, string.Empty, string.Empty, look: async content =>
        {
            if (!late)
            {
                await content.Probing;
            }

            content.Name = "The Witcher 3: Wild Hunt";
            engine.KnownPlacesHeld?.SetResult();
            await content.Probing;

            Assert.Equal(string.Empty, content.Choice.Folder);
            Assert.True(Row(content, Witcher3).InYourList);
            Assert.False(content.AddState.IsEnabled);
        });

        Assert.Empty(engine.Saves);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-313")]
    public async Task A_folder_another_game_uses_is_warned_about_and_can_still_be_added()
    {
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"))
        {
            SaveProbe = (_, text, _) => Task.FromResult(new SaveFolderProbe(text, SaveFolderKind.Found, 4, 3_400_000, null, null, false, "Alpha Quest")),
        };

        await AskAsync(engine, "Beta Quest", "D:/Saves/Alpha", look: content =>
        {
            Assert.Equal(FoundFourFiles() + Environment.NewLine + ShellViewModel.Format(Strings.SaveFolder_Shared, "Alpha Quest"), content.Choice.StatusText);
            Assert.Equal(BandTone.Warn, content.Choice.StatusTone);
            Assert.True(content.AddState.IsEnabled);
            return Task.CompletedTask;
        });

        Assert.Equal("D:/Saves/Alpha", engine.Catalog.Data.Games.Single(game => game.Id == "beta-quest").SaveDirTemplate);
    }

    [Theory]
    [InlineData("add")]
    [InlineData("cancel")]
    [Trait("Behavior", "BHV-UI-256")]
    public async Task Closing_the_dialog_stops_the_check_that_still_walks_the_folder(string press)
    {
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        engine.SaveProbe = async (_, _, token) =>
        {
            entered.TrySetResult();
            try
            {
                await Task.Delay(System.Threading.Timeout.Infinite, token);
            }
            finally
            {
                stopped.TrySetResult();
            }

            return null!;
        };
        var dialogs = new FakeDialogs
        {
            WhileOpen = async (request, _) =>
            {
                var content = (AddGameViewModel)request.Content!;
                content.Name = "Beta Quest";
                content.Choice.Folder = "D:/";
                await entered.Task;
                Assert.Equal(Strings.State_Checking, content.Choice.StatusText);
                Assert.Equal(BandTone.Mute, content.Choice.StatusTone);
                Assert.False(content.AddState.IsEnabled);
            },
            Answer = _ => press,
        };
        using ShellViewModel shell = FlowOver(engine, dialogs);

        await shell.AddGame.RunAsync(engine.Catalog, null, Ct).WaitAsync(Timeout, Ct);

        await stopped.Task.WaitAsync(Timeout, Ct);
        Assert.Empty(engine.Saves);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-260")]
    public async Task A_suggestion_taken_before_this_PC_answered_gets_its_folder_afterwards()
    {
        FakeEngine engine = WithKnownPlaces();
        engine.KnownPlacesHeld = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await AskAsync(engine, string.Empty, string.Empty, press: "cancel", look: async content =>
        {
            content.Name = "witcher";
            content.Take(Row(content, Witcher3));
            Assert.Equal(string.Empty, content.Choice.Folder);

            engine.KnownPlacesHeld.SetResult();
            await content.Probing;

            Assert.Equal("D:/KG/Witcher3", content.Choice.Folder);
            Assert.False(content.IsSuggestionListOpen);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-260")]
    public async Task A_label_in_brackets_after_the_name_of_a_known_game_keeps_its_folder_and_any_other_word_does_not()
    {
        FakeEngine engine = WithKnownPlaces();

        await AskAsync(engine, string.Empty, string.Empty, press: "cancel", look: async content =>
        {
            await content.Probing;
            content.Name = "The Witcher 3: Wild Hunt";
            Assert.Equal("D:/KG/Witcher3", content.Choice.Folder);

            foreach (string label in (string[])[" ", " (", " (GOG)"])
            {
                content.Name = "The Witcher 3: Wild Hunt" + label;
                Assert.Equal("D:/KG/Witcher3", content.Choice.Folder);
            }

            Assert.Equal("the-witcher-3-wild-hunt-gog", content.Id);

            content.Name = "The Witcher 3: Wild Hunt Remake";
            Assert.Equal(string.Empty, content.Choice.Folder);
        });
    }

    // ---- backups of a removed game under the same id

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [Trait("Behavior", "BHV-UI-316")]
    public async Task Backups_that_wait_under_the_id_of_the_name_are_announced_and_do_not_stop_the_player(int count)
    {
        var engine = new FakeEngine(("alpha-quest", "Alpha Quest"))
        {
            Listing = game => new ArchiveListing(true, game.Value == "beta-quest" ? [.. Enumerable.Range(1, count).Select(day => Reports.Archive(game.Value, new DateTime(2026, 12, day)))] : []),
        };

        await AskAsync(engine, "Beta Quest", "D:/Saves/Beta", press: "cancel", look: async content =>
        {
            await UntilAsync(() => content.BackupsMessage is not null);
            Assert.Equal(count == 1 ? Strings.AddGame_BackupsWaiting_One : Fmt(Strings.AddGame_BackupsWaiting_Many, "3"), content.BackupsMessage);
            Assert.True(content.AddState.IsEnabled);

            content.Name = "Gamma Quest";
            Assert.Null(content.BackupsMessage);
        });
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        limit.CancelAfter(Timeout);
        while (!condition())
        {
            await Task.Delay(10, limit.Token);
        }
    }

    // ---- a folder that does not exist yet (D-03)

    [Fact]
    [Trait("Behavior", "BHV-UI-261")]
    public async Task A_suggested_folder_that_does_not_exist_yet_is_accepted_with_a_note_and_a_typed_one_is_refused()
    {
        FakeEngine engine = WithKnownPlaces();
        engine.SaveProbe = (_, text, _) => Task.FromResult(Probed(text, SaveFolderKind.Missing));

        await AskAsync(engine, string.Empty, string.Empty, look: async content =>
        {
            await TakeAsync(content, "witcher", Witcher2);
            Assert.Equal(Strings.AddGame_NotSavedYet, content.Choice.StatusText);
            Assert.True(content.AddState.IsEnabled);

            content.Choice.Folder = "D:/KG/Witcher2x";
            await content.Choice.Settled;
            Assert.Equal(Strings.SaveFolder_Missing, content.Choice.StatusText);
            Assert.False(content.AddState.IsEnabled);

            content.Choice.Folder = "D:/KG/Witcher2";
            await content.Choice.Settled;
            Assert.True(content.AddState.IsEnabled);
        });

        Assert.Equal("D:/KG/Witcher2", engine.Catalog.Data.Games.Single(game => game.Id == Witcher2).SaveDirTemplate);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-261")]
    public async Task A_check_of_the_suggested_folder_that_answers_after_the_text_was_edited_does_not_let_the_new_text_pass()
    {
        var held = new TaskCompletionSource<SaveFolderProbe>(TaskCreationOptions.RunContinuationsAsynchronously);
        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        FakeEngine engine = WithKnownPlaces();
        engine.SaveProbe = (_, text, _) =>
        {
            if (text != "D:/KG/Witcher2")
            {
                return Task.FromResult(Probed(text, SaveFolderKind.Missing));
            }

            asked.TrySetResult();
            return held.Task;
        };

        await AskAsync(engine, string.Empty, string.Empty, look: async content =>
        {
            await content.Probing;
            content.Name = "witcher";
            content.Take(Row(content, Witcher2));
            Task first = content.Choice.Settled;
            await asked.Task;

            content.Choice.Folder = "D:/Typed";
            await content.Choice.Settled;
            held.SetResult(Probed("D:/KG/Witcher2", SaveFolderKind.Missing));
            await first;

            Assert.Equal(Strings.SaveFolder_Missing, content.Choice.StatusText);
            Assert.False(content.AddState.IsEnabled);
        });

        Assert.Empty(engine.Saves);
    }

    // ---- the list in the dialog

    private static async Task<(ShellDialog Dialog, AddGameViewModel Content, TextBox Name, Popup List)> OpenDialogAsync(WindowRig rig)
    {
        rig.Shell.AddGame.Command.Execute(null);
        await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any());
        ShellDialog dialog = Visuals.All(rig.Window).OfType<ShellDialog>().Single();
        var content = Assert.IsType<AddGameViewModel>(((DialogRequest)dialog.DataContext).Content);
        await rig.UntilAsync(() => content.Probing.IsCompleted);
        TextBox name = Visuals.Get<TextBox>(dialog, "AddGameName");
        name.Focus();
        Popup? list = Visuals.Find<Popup>(dialog, "AddGameSuggestions");
        Assert.NotNull(list);
        return (dialog, content, name, list);
    }

    private static List<string> ShownTexts(Popup list) =>
        [.. Visuals.All(list.Child).OfType<TextBlock>().Where(block => block.IsVisible && block.Text.Length > 0).Select(block => block.Text)];

    private static ListBox Items(Popup list) => Visuals.Get<ListBox>(list.Child, "AddGameSuggestionList");

    [Fact]
    [Trait("Behavior", "BHV-UI-305")]
    public async Task The_highlighted_suggestion_has_the_accent_bar_of_a_selected_game()
    {
        await host.InvokeAsync(async () =>
        {
            ThemeTokens.Attach(Application.Current);
            using WindowRig rig = await WindowRig.OpenAsync(WithKnownPlaces());
            (_, AddGameViewModel content, TextBox name, Popup list) = await OpenDialogAsync(rig);
            await TypeAsync(rig, name, "witcher");

            Press(name, Key.Down);
            await rig.SettleAsync();
            ListBoxItem[] rows = [.. Visuals.All(list.Child).OfType<ListBoxItem>()];
            Assert.Single(rows, row => row.IsSelected);
            foreach (ListBoxItem row in rows)
            {
                Border bar = Visuals.Get<Border>(row, "Bar");
                Assert.Equal(row.IsSelected, bar.IsVisible);
                if (row.IsSelected)
                {
                    Assert.Equal(3, bar.Width); // The drawn width is rounded to whole pixels of the display.
                    Assert.Same(Application.Current.FindResource("SavegameBunkerAccentBrush"), bar.Background);
                }
            }
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-259")]
    public async Task A_game_already_in_the_list_has_a_grey_name_and_is_not_faded()
    {
        await host.InvokeAsync(async () =>
        {
            ThemeTokens.Attach(Application.Current);
            using WindowRig rig = await WindowRig.OpenAsync(WithKnownPlaces());
            (_, _, TextBox name, Popup list) = await OpenDialogAsync(rig);
            await TypeAsync(rig, name, "witcher");

            object t2 = Application.Current.FindResource("SavegameBunkerT2Brush");
            ListBoxItem[] rows = [.. Visuals.All(list.Child).OfType<ListBoxItem>()];
            int listed = 0;
            foreach (ListBoxItem row in rows)
            {
                TextBlock[] texts = [.. Visuals.All(row).OfType<TextBlock>().Where(block => block.IsVisible)];
                TextBlock title = texts.First(block => block.Text != Strings.AddGame_InYourList);
                bool inList = texts.Any(block => block.Text == Strings.AddGame_InYourList);
                listed += inList ? 1 : 0;
                Assert.Equal(inList, ReferenceEquals(t2, title.Foreground));
                Assert.All(Visuals.All(row).OfType<FrameworkElement>(), element => Assert.Equal(1, element.Opacity));
            }

            Assert.True(listed > 0 && listed < rows.Length, "The list needs a game that is listed and one that is not.");
        });
    }

    // Types without a wait, so the list is still open when the next key follows.
    private static void OpenList(TextBox name, Popup list, string text)
    {
        name.Text = text;
        Assert.True(list.IsOpen);
    }

    private static async Task TypeAsync(WindowRig rig, TextBox name, string text)
    {
        name.Text = text;
        await rig.SettleAsync();
    }

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-259")]
    public async Task The_list_opens_under_the_name_and_shows_its_rows_and_lines_in_the_theme(ApplicationTheme theme)
    {
        host.Binding.Clear();

        await host.InvokeAsync(async () =>
        {
            ThemeTokens.Attach(Application.Current);
            ApplicationTheme before = ApplicationThemeManager.GetAppTheme();
            ApplicationThemeManager.Apply(theme, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
            try
            {
                using WindowRig rig = await WindowRig.OpenAsync(WithKnownPlaces());
                (_, _, TextBox name, Popup list) = await OpenDialogAsync(rig);
                Assert.False(list.IsOpen);

                await TypeAsync(rig, name, "witcher");
                Assert.True(list.IsOpen);
                Assert.Equal(5, Items(list).Items.Count);
                Assert.Same(name, list.PlacementTarget);
                List<string> texts = ShownTexts(list);
                Assert.Contains("The Witcher 3: Wild Hunt", texts);
                Assert.Contains(Fmt(Strings.AddGame_FolderFound, "D:/KG/Witcher3"), texts);
                Assert.Contains(Strings.AddGame_InYourList, texts);
                var surface = Assert.IsType<Border>(list.Child);
                Assert.Same(Application.Current.FindResource("SavegameBunkerSurfBrush"), surface.Background);

                await TypeAsync(rig, name, "witch");
                Assert.Contains(Fmt(Strings.AddGame_MoreMatches, 8, 9), ShownTexts(list));

                await TypeAsync(rig, name, "tw3");
                Assert.Contains(Fmt(Strings.AddGame_AlsoKnownAs, "TW3"), ShownTexts(list));

                await TypeAsync(rig, name, "zzqx");
                Assert.Equal([Strings.AddGame_NoMatch], ShownTexts(list));

                await TypeAsync(rig, name, string.Empty);
                Assert.False(list.IsOpen);
                Assert.Empty(host.Binding.Errors);
            }
            finally
            {
                ApplicationThemeManager.Apply(before, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
            }
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-264")]
    public async Task The_dialog_keeps_its_width_while_the_player_types()
    {
        FakeEngine engine = WithKnownPlaces();
        engine.SaveProbe = (_, text, _) => Task.FromResult(new SaveFolderProbe(
            text, SaveFolderKind.Found, 1, 1, new FolderOverlap("Beta", OverlapRelation.SaveFolderContainsBackup), "D:/A backup folder/with a long name", false));
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            (ShellDialog dialog, AddGameViewModel content, TextBox name, Popup list) = await OpenDialogAsync(rig);
            double empty = dialog.ActualWidth;

            await TypeAsync(rig, name, "witcher");
            Assert.Equal(empty, dialog.ActualWidth);
            Assert.Equal(name.ActualWidth, ((FrameworkElement)list.Child).ActualWidth, 1.0);

            Visuals.Get<TextBox>(dialog, "FolderBox").Text = "D:/" + new string('x', 120);
            await content.Choice.Settled;
            await rig.UntilAsync(() => content.Choice.StatusTone != BandTone.Mute);
            await rig.SettleAsync();
            Assert.Equal(empty, dialog.ActualWidth);
        });
    }

    // The keys of the spike: the control the plan named failed it, so this is the list that replaced it.
    [Fact]
    [Trait("Behavior", "BHV-UI-262")]
    public async Task Down_and_Up_move_the_highlight_Enter_takes_it_and_Esc_closes_the_list_and_not_the_dialog()
    {
        host.Binding.Clear();

        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(WithKnownPlaces());
            (_, AddGameViewModel content, TextBox name, Popup list) = await OpenDialogAsync(rig);
            await TypeAsync(rig, name, "witcher");

            // Focus taken by another window closes the list, by design (BHV-UI-262), and a second test run on the PC takes it at
            // any wait. So each set of keys opens the list and follows in the same turn of the UI thread.
            OpenList(name, list, "witche");
            OpenList(name, list, "witcher");
            Press(name, Key.Down);
            Assert.Equal(0, Items(list).SelectedIndex);
            Press(name, Key.Up);
            Assert.Equal(0, Items(list).SelectedIndex);

            // The first row is in the list already: Enter leaves everything as it is.
            Press(name, Key.Enter);
            Assert.True(list.IsOpen);
            Assert.Equal("witcher", name.Text);

            Press(name, Key.Down);
            Press(name, Key.Enter);
            await rig.SettleAsync();
            Assert.False(list.IsOpen);
            Assert.Equal("The Witcher 3: Wild Hunt", name.Text);
            Assert.Equal("D:/KG/Witcher3", content.Choice.Folder);
            Assert.False(rig.Shell.FlowTask.IsCompleted, "Enter on a suggestion closed the dialog.");

            OpenList(name, list, "witcher");
            for (int i = 0; i < 9; i++)
            {
                Press(name, Key.Down);
            }

            Assert.Equal(4, Items(list).SelectedIndex);
            Press(name, Key.Escape);
            await rig.SettleAsync();
            Assert.False(list.IsOpen);
            Assert.False(rig.Shell.FlowTask.IsCompleted, "Esc with the list open closed the dialog.");

            // Enter with the list open and nothing highlighted closes the list and presses no button.
            OpenList(name, list, "witche");
            Press(name, Key.Enter);
            await rig.SettleAsync();
            Assert.False(list.IsOpen);
            Assert.False(rig.Shell.FlowTask.IsCompleted, "Enter with the list open closed the dialog.");

            Press(name, Key.Escape);
            await rig.UntilAsync(() => rig.Shell.FlowTask.IsCompleted);
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-262")]
    public async Task A_click_takes_a_row_and_the_list_closes_when_the_focus_leaves_the_name_or_the_dialog_scrolls()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(WithKnownPlaces());
            (ShellDialog dialog, AddGameViewModel content, TextBox name, Popup list) = await OpenDialogAsync(rig);

            await TypeAsync(rig, name, "witcher");
            var item = (ListBoxItem)Items(list).ItemContainerGenerator.ContainerFromIndex(1);
            item.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseUpEvent });
            await rig.SettleAsync();
            Assert.Equal("The Witcher 3: Wild Hunt", content.Name);
            Assert.False(list.IsOpen);

            await TypeAsync(rig, name, "witcher");
            Assert.True(list.IsOpen);
            Visuals.Get<TextBox>(dialog, "FolderBox").Focus();
            await rig.SettleAsync();
            Assert.False(list.IsOpen);

            // A small window at 150 percent makes the middle of the dialog scroll; the list does not follow, so it goes.
            rig.Window.Width = 1000;
            rig.Window.Height = 500;
            Scaling.Apply(rig.Window, 1.5);
            await rig.SettleAsync();
            name.Focus();
            var scroll = Visuals.Get<ScrollViewer>(dialog, "DialogScroll");
            scroll.ScrollToTop();
            await rig.SettleAsync();
            await TypeAsync(rig, name, "witche");
            Assert.True(list.IsOpen);
            Assert.True(scroll.ScrollableHeight > 0, "The dialog has nothing to scroll.");
            scroll.ScrollToVerticalOffset(scroll.VerticalOffset + 40);
            await rig.SettleAsync();
            Assert.False(list.IsOpen);

            Press(name, Key.Escape);
            await rig.UntilAsync(() => rig.Shell.FlowTask.IsCompleted);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Behavior", "BHV-UI-261")]
    public async Task A_suggestion_is_written_with_the_id_and_the_folder_of_the_table_whether_or_not_the_folder_exists(bool exists)
    {
        using WorldRig rig = await WorldRig.OpenAsync(AppWorld.Create(("alpha", "Alpha Quest")));
        string folder = Path.Combine(rig.World.Root, "profile", "Documents", "The Witcher 3", "gamesaves");
        if (exists)
        {
            Directory.CreateDirectory(folder);
        }

        rig.Dialogs.Answer = request =>
        {
            if (request.Content is not AddGameViewModel content)
            {
                return request.DismissId;
            }

            content.Probing.GetAwaiter().GetResult();
            rig.Ui.RunPending();
            content.Name = "witcher 3";
            content.Take(Assert.Single(content.Suggestions, row => row.Game.Id == Witcher3));
            content.Choice.Settled.GetAwaiter().GetResult();
            rig.Ui.RunPending();
            return "add";
        };
        await RunCommandAsync(rig);

        Assert.Single(rig.Dialogs.Requests);
        using JsonDocument written = JsonDocument.Parse(
            await File.ReadAllTextAsync(rig.World.CatalogPath, Ct), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        JsonElement added = written.RootElement.GetProperty("games").EnumerateArray().Single(game => game.GetProperty("id").GetString() == Witcher3);
        Assert.Equal("The Witcher 3: Wild Hunt", added.GetProperty("displayName").GetString());
        Assert.Equal("%DOCUMENTS%/The Witcher 3/gamesaves", added.GetProperty("saveDirTemplate").GetString());
        Assert.Equal(exists, Directory.Exists(folder));
    }

    private sealed class InlineDispatcher : IUiDispatcher
    {
        public void Post(Action action) => action();
    }
}
