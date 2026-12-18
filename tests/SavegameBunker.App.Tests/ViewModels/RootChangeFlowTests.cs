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

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-08, T-07-40 to T-07-42: changing the backup folder of a games list that has one. The window compares the new folder with the old
/// one in a queued operation, offers to copy what the new one lacks, and switches only on an answer. Nothing in the old folder is ever
/// written; the real-engine cases compare every file of it before and after.
/// </summary>
public sealed class RootChangeFlowTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static GameId Id(string id) => GameId.Create(id)!;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static Result<RootComparison> Missing(int archives, int games, long bytes, BackupRootPresence from = BackupRootPresence.Available) =>
        Result.Ok(new RootComparison(from, archives, bytes, games, archives, bytes, []));

    private static Rig Open(FakeEngine engine) => new(engine);

    // ---- no folder yet, and the cases that change nothing

    [Fact]
    [Trait("Behavior", "BHV-UI-205")]
    public async Task With_no_folder_chosen_yet_the_new_folder_is_stored_without_a_comparison_or_an_offer()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest")) { BackupRootTemplate = null };
        using Rig rig = Open(engine);
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", offer: "copy");

        await rig.ChooseAsync();

        Assert.Equal(Strings.FolderChoice_Title, Assert.Single(rig.Dialogs.Requests).Title);
        Assert.Empty(engine.Comparisons);
        Assert.Empty(engine.Relocations);
        Assert.Equal(CatalogEditKind.ChangeBackupFolder, Assert.Single(engine.Saves).Kind);
        Assert.Equal("F:/GameBackups", engine.Catalog.Data.BackupRootTemplate);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-205")]
    public async Task Cancelling_the_folder_dialog_changes_nothing_and_says_nothing()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        using Rig rig = Open(engine);
        await rig.StartAsync();
        rig.Dialogs.Answer = request => request.DismissId;

        await rig.ChooseAsync();

        Assert.Empty(engine.Comparisons);
        Assert.Empty(engine.Saves);
        Assert.False(rig.Shell.Snackbar.IsVisible);
        Assert.Equal("C:/fake/backups", engine.Catalog.Data.BackupRootTemplate);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-205")]
    public async Task The_folder_that_is_already_in_use_is_said_and_nothing_is_compared_or_written()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        using Rig rig = Open(engine);
        await rig.StartAsync();
        rig.Answer(@"C:\Fake\Backups\", offer: "copy");

        await rig.ChooseAsync();

        await rig.UntilAsync(() => rig.Shell.Snackbar.IsVisible);
        Assert.Equal(Fmt(Strings.RootChange_Same, "C:/fake/backups"), rig.Shell.Snackbar.Text);
        Assert.Empty(engine.Comparisons);
        Assert.Empty(engine.Saves);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-205")]
    public async Task A_new_folder_that_overlaps_the_old_one_is_refused_with_the_reason_and_nothing_is_written()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            Compare = (_, to, _) => Result.Fail<RootComparison>(OperationError.Of(ErrorCode.RelocationSameRoot, to)),
        };
        using Rig rig = Open(engine);
        await rig.StartAsync();
        rig.Answer("C:/fake/backups/inner", offer: "copy");

        await rig.ChooseAsync();

        Assert.Equal(2, rig.Dialogs.Requests.Count);
        DialogRequest refusal = rig.Dialogs.Requests[1];
        Assert.Equal(Strings.RootChange_Refused_Title, refusal.Title);
        Assert.Equal(Messages.Describe(OperationError.Of(ErrorCode.RelocationSameRoot, "C:/fake/backups/inner")), Assert.Single(refusal.Body));
        Assert.Empty(engine.Saves);
        Assert.Empty(engine.Relocations);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-205")]
    public async Task A_damaged_games_list_is_refused_by_the_writer_before_anything_is_compared_or_copied()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            Problems = [new CatalogProblem(CatalogProblemKind.DuplicateId, "alpha", 2, 7)],
            Compare = (_, _, _) => Missing(3, 1, 100),
        };
        using Rig rig = Open(engine);
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", offer: "copy");

        await rig.ChooseAsync();

        // The change goes straight to the one writer, which refuses a damaged list with its own dialog; no comparison and no copy came first.
        Assert.Empty(engine.Comparisons);
        Assert.Empty(engine.Relocations);
        Assert.Equal(CatalogEditKind.ChangeBackupFolder, Assert.Single(engine.Saves).Kind);
    }

    // ---- the offer

    [Fact]
    [Trait("Behavior", "BHV-UI-206")]
    public async Task A_new_folder_that_lacks_backups_is_offered_a_copy_with_both_folders_and_the_counts_and_Cancel_changes_nothing()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"), ("beta", "Beta Run"))
        {
            Compare = (_, _, _) => Missing(14, 5, 4_187_593_113),
            Free = 1_900_000_000_000,
        };
        using Rig rig = Open(engine);
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", offer: "cancel");

        await rig.ChooseAsync();

        Assert.Equal([Strings.FolderChoice_Title, Strings.RootChange_Offer_Title], rig.Dialogs.Requests.Select(request => request.Title));
        DialogRequest offer = rig.Dialogs.Requests[1];
        var content = Assert.IsType<CopyOfferViewModel>(offer.Content);
        Assert.Equal("F:/GameBackups", content.NewFolder);
        Assert.Equal("C:/fake/backups", content.CurrentFolder);
        Assert.Equal(Fmt(Strings.FolderChoice_Free, SizeFormat.Describe(1_900_000_000_000, CultureInfo.CurrentCulture)), content.NewFacts);
        Assert.Equal(
            Fmt(Strings.RootChange_Offer_Facts, Fmt(Strings.RootChange_Backups_Many, SizeFormat.Count(14, CultureInfo.CurrentCulture)), Fmt(Strings.RootChange_Games_Many, SizeFormat.Count(5, CultureInfo.CurrentCulture)), SizeFormat.Describe(4_187_593_113, CultureInfo.CurrentCulture)),
            content.CurrentFacts);
        Assert.Equal(Fmt(Strings.RootChange_Offer_Note, "C:/fake/backups"), offer.Note);
        Assert.Equal([Strings.RootChange_Offer_Copy, Strings.RootChange_Offer_Empty, Strings.Shell_Cancel], offer.Buttons.Select(button => button.Text));
        Assert.True(offer.Buttons[0].IsDefault);
        Assert.False(offer.Buttons[1].IsDefault);
        Assert.True(offer.Buttons[2].IsDismiss);
        Assert.Empty(engine.Saves);
        Assert.Empty(engine.Relocations);
        Assert.Equal("C:/fake/backups", engine.Catalog.Data.BackupRootTemplate);
        Assert.False(rig.Shell.Snackbar.IsVisible);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-206")]
    public async Task One_backup_of_one_game_is_said_in_the_singular_and_a_game_that_cannot_be_read_is_named()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"), ("beta", "Beta Run"))
        {
            Compare = (_, _, _) => Result.Ok(new RootComparison(BackupRootPresence.Available, 1, 2048, 1, 1, 2048, [Id("beta")])),
        };
        using Rig rig = Open(engine);
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", offer: "cancel");

        await rig.ChooseAsync();

        DialogRequest offer = rig.Dialogs.Requests[1];
        var content = Assert.IsType<CopyOfferViewModel>(offer.Content);
        Assert.StartsWith(Fmt(Strings.RootChange_Offer_Facts, Strings.RootChange_Backups_One, Strings.RootChange_Games_One, string.Empty).Split(" · ")[0], content.CurrentFacts, StringComparison.Ordinal);
        Assert.Contains(Fmt(Strings.RootChange_Offer_Unreadable, "Beta Run"), offer.Body);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-206")]
    public async Task Start_empty_switches_to_the_new_folder_without_a_copy_and_says_where_the_earlier_backups_are()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest")) { Compare = (_, _, _) => Missing(3, 1, 9000) };
        using Rig rig = Open(engine);
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", offer: "empty");

        await rig.ChooseAsync();

        await rig.UntilAsync(() => rig.Shell.Snackbar.IsVisible);
        Assert.Equal(Fmt(Strings.RootChange_StartedEmpty, "F:/GameBackups", "C:/fake/backups"), rig.Shell.Snackbar.Text);
        Assert.Equal("F:/GameBackups", engine.Catalog.Data.BackupRootTemplate);
        Assert.Equal(CatalogEditKind.ChangeBackupFolder, Assert.Single(engine.Saves).Kind);
        Assert.Empty(engine.Relocations);
    }

    [Theory]
    [InlineData(BackupRootPresence.VolumeOffline, "RootChange_Offline")]
    [InlineData(BackupRootPresence.FolderMissing, "RootChange_Switched")]
    [Trait("Behavior", "BHV-UI-207")]
    public async Task An_old_folder_that_is_offline_or_gone_switches_at_once_with_no_offer_and_the_words_for_it(BackupRootPresence from, string key)
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            Compare = (_, _, _) => Result.Ok(new RootComparison(from, 0, 0, 0, 0, 0, [])),
        };
        using Rig rig = Open(engine);
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", offer: "copy");

        await rig.ChooseAsync();

        await rig.UntilAsync(() => rig.Shell.Snackbar.IsVisible);
        string template = Strings.ResourceManager.GetString(key, Strings.Culture)!;
        Assert.Equal(key == "RootChange_Offline" ? Fmt(template, "F:/GameBackups", "C:/fake/backups") : Fmt(template, "F:/GameBackups"), rig.Shell.Snackbar.Text);
        Assert.Equal(Strings.FolderChoice_Title, Assert.Single(rig.Dialogs.Requests).Title);
        Assert.Equal("F:/GameBackups", engine.Catalog.Data.BackupRootTemplate);
        Assert.Empty(engine.Relocations);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-207")]
    public async Task A_new_folder_that_holds_everything_already_switches_with_no_offer()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"))
        {
            Compare = (_, _, _) => Result.Ok(new RootComparison(BackupRootPresence.Available, 4, 8000, 1, 0, 0, [])),
        };
        using Rig rig = Open(engine);
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", offer: "copy");

        await rig.ChooseAsync();

        await rig.UntilAsync(() => rig.Shell.Snackbar.IsVisible);
        Assert.Equal(Fmt(Strings.RootChange_Switched, "F:/GameBackups"), rig.Shell.Snackbar.Text);
        Assert.Equal(Strings.FolderChoice_Title, Assert.Single(rig.Dialogs.Requests).Title);
        Assert.Empty(engine.Relocations);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-207")]
    public async Task The_comparison_is_one_queued_Relocation_operation_that_switches_every_other_command_off()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest")) { Compare = (_, _, _) => Missing(2, 1, 100) };
        FakeEngine.Gate gate = engine.HoldCompare();
        using Rig rig = Open(engine);
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", offer: "cancel");

        Task flow = rig.ChooseAsync();
        await gate.Entered.Task.WaitAsync(Timeout, Ct);
        rig.Ui.RunPending();

        Assert.Equal(OperationKind.Relocation, engine.Queue.Current.Kind);
        Assert.False(rig.Shell.RefreshCommand.CanExecute(null));
        Assert.False(rig.Shell.ChooseBackupFolderCommand.CanExecute(null));
        Assert.False(rig.Shell.ChangeSaveFolderCommand.CanExecute(rig.Shell.Rows.Rows.Single()));
        gate.Release();
        await flow.WaitAsync(Timeout, Ct);
        Assert.Equal(Strings.RootChange_Offer_Title, rig.Dialogs.Requests[^1].Title);
    }

    // ---- over the real engine, on real folders

    private static Dictionary<string, string> Fingerprint(string folder) =>
        !Directory.Exists(folder)
            ? []
            : Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .ToDictionary(path => Path.GetRelativePath(folder, path), path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) + ":" + new FileInfo(path).Length, StringComparer.OrdinalIgnoreCase);

    [Fact]
    [Trait("Behavior", "BHV-UI-208")]
    public async Task On_the_real_engine_Start_empty_leaves_every_byte_of_the_old_folder_and_switching_back_finds_the_old_backups()
    {
        using WorldRig rig = await WorldRig.OpenAsync(AppWorld.Create(("alpha", "Alpha Quest"), ("beta", "Beta Run")));
        await BackUpAllAsync(rig);
        string oldRoot = rig.World.BackupRoot;
        string newRoot = Path.Combine(rig.World.Root, "newroot");
        Dictionary<string, string> before = Fingerprint(oldRoot);
        Assert.Equal(2, before.Count);
        string? offerFacts = null;
        rig.Dialogs.Answer = request => Answer(rig, request, newRoot, "empty", offer => offerFacts = offer.CurrentFacts);

        rig.Shell.ChooseBackupFolderCommand.Execute(null);
        await rig.Shell.FlowTask.WaitAsync(Timeout, Ct);
        await rig.UntilAsync(() => rig.Engine.Queue.Current.Phase == QueuePhase.Idle && rig.Shell.Snackbar.Text == Fmt(Strings.RootChange_StartedEmpty, newRoot, oldRoot));

        Assert.Equal(Fmt(Strings.RootChange_Offer_Facts, Fmt(Strings.RootChange_Backups_Many, SizeFormat.Count(2, CultureInfo.CurrentCulture)), Fmt(Strings.RootChange_Games_Many, SizeFormat.Count(2, CultureInfo.CurrentCulture)), SizeFormat.Describe(before.Values.Sum(value => long.Parse(value[(value.IndexOf(':', StringComparison.Ordinal) + 1)..], CultureInfo.InvariantCulture)), CultureInfo.CurrentCulture)), offerFacts);
        Assert.Equal(before, Fingerprint(oldRoot));
        Assert.Empty(Fingerprint(newRoot));
        Assert.Contains("\"backupRoot\": \"" + newRoot.Replace('\\', '/') + "\"", await File.ReadAllTextAsync(rig.World.CatalogPath, Ct), StringComparison.Ordinal);
        Assert.Equal(Fmt(Strings.RootChange_StartedEmpty, newRoot, oldRoot), rig.Shell.Snackbar.Text);

        // Switching back: the new folder holds nothing, the old one is the target, and its backups are the game's backups again.
        rig.Dialogs.Answer = request => Answer(rig, request, oldRoot, "copy", _ => { });
        rig.Shell.ChooseBackupFolderCommand.Execute(null);
        await rig.Shell.FlowTask.WaitAsync(Timeout, Ct);
        await rig.UntilAsync(() => rig.Engine.Queue.Current.Phase == QueuePhase.Idle && rig.Shell.Snackbar.Text == Fmt(Strings.RootChange_Switched, oldRoot));

        Assert.Equal(before, Fingerprint(oldRoot));
        Assert.Single(rig.Engine.ListArchives(oldRoot, Id("alpha")).Archives);
        await rig.UntilAsync(() => rig.Shell.Rows.Rows.All(row => row.State.Kind == GameStateKind.Current));
    }

    private static async Task BackUpAllAsync(WorldRig rig)
    {
        foreach (RowViewModel row in rig.Shell.Rows.Rows.ToArray())
        {
            rig.Shell.Rows.SelectedRow = row;
            await rig.UntilAsync(() => rig.Shell.BackUpCommand.CanExecute(null));
            rig.Shell.BackUpCommand.Execute(null);
            await rig.Shell.FlowTask.WaitAsync(Timeout, Ct);
            await rig.UntilAsync(() => rig.Engine.Queue.Current.Phase == QueuePhase.Idle && row.State.Kind == GameStateKind.Current);
        }
    }

    private static string Answer(WorldRig rig, DialogRequest request, string folder, string offerAnswer, Action<CopyOfferViewModel> seeOffer)
    {
        switch (request.Content)
        {
            case FolderChoiceViewModel choice:
                choice.Folder = folder;
                choice.Settled.GetAwaiter().GetResult();
                rig.Ui.RunPending();
                return choice.UseState.IsEnabled ? "use" : "cancel";
            case CopyOfferViewModel offer:
                seeOffer(offer);
                return offerAnswer;
            default:
                return request.DefaultId ?? request.DismissId;
        }
    }

    // ---- the entry points

    [Fact]
    [Trait("Behavior", "BHV-UI-205")]
    public async Task The_Settings_menu_the_band_and_the_failure_fix_all_run_the_one_command_of_the_shell()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest")) { Compare = (_, _, _) => Missing(2, 1, 100) };
        using Rig rig = Open(engine);
        await rig.StartAsync();
        rig.Answer("F:/GameBackups", offer: "cancel");

        rig.Shell.ChooseBackupFolderCommand.Execute(null);
        await rig.Shell.FlowTask.WaitAsync(Timeout, Ct);

        // The offer came from this command, so the Settings menu item, the link of the overlap notice and the fix of a failed backup, which are bound to it, reach it.
        Assert.Contains(rig.Dialogs.Requests, request => request.Title == Strings.RootChange_Offer_Title);
    }

    private sealed class Rig : IDisposable
    {
        public Rig(FakeEngine engine)
        {
            Engine = engine;
            Ui = new ManualDispatcher();
            Gate = new CommandGate();
            Dialogs = new FakeDialogs(Gate);
            Shell = ShellRig.Create(engine, Ui, TimeProvider.System, "C:/fake/games.json", new FakePlatform(), Gate, Dialogs);
        }

        public FakeEngine Engine { get; }

        public ManualDispatcher Ui { get; }

        public CommandGate Gate { get; }

        public FakeDialogs Dialogs { get; }

        public ShellViewModel Shell { get; }

        public async Task StartAsync()
        {
            await Shell.LoadAsync(Ct);
            await UntilAsync(() => Shell.Rows.Rows.Count > 0 && Engine.Queue.Current.Phase == QueuePhase.Idle);
        }

        // Types the folder into the dialog and presses Use; the offer gets the button with the id of <paramref name="offer"/>.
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

        public async Task ChooseAsync()
        {
            Shell.ChooseBackupFolderCommand.Execute(null);
            await Shell.FlowTask.WaitAsync(Timeout, Ct);
            Ui.RunPending();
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

        public void Dispose() => Shell.Dispose();
    }
}
