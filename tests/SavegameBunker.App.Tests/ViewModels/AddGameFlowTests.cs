using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;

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
            await rig.UntilAsync(() => content.Choice.StatusText is not null);

            TextBlock message = Visuals.Get<TextBlock>(dialog, "AddGameIdMessage");
            Assert.True(message.IsVisible);
            Assert.Equal(Strings.AddGame_Similar, message.Text);
            Assert.Same(Application.Current.FindResource("SavegameBunkerBadBrush"), message.Foreground);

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
        using ShellViewModel shell = FlowOver(engine, dialogs, new FakePlatform { PickedFolder = "D:/Picked" });

        await shell.AddGame.RunAsync(engine.Catalog, null, Ct).WaitAsync(Timeout, Ct);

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

    private sealed class InlineDispatcher : IUiDispatcher
    {
        public void Post(Action action) => action();
    }
}
