using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.Tests;

/// <summary>
/// The tracer of Phase 7 (APP-03): one game is backed up from a real window, through the command gate, the
/// operation queue and the real engine, and the row says so. The window, the view models, the queue bridge and
/// the engine are the shipped ones; only the clock hop is the test's manual dispatcher.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class ShellTracerTests(StaHost host)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Behavior", "BHV-UI-100")]
    public async Task A_game_is_backed_up_from_the_window_and_its_row_changes_from_never_to_just_now()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        var dispatcher = new ManualDispatcher();
        ShellViewModel? shell = null;
        host.Binding.Clear();

        // The folder exists, so the first check reads "never backed up" and not "folder missing".
        Directory.CreateDirectory(world.BackupRoot);

        try
        {
            await host.InvokeAsync(async () =>
            {
                var gate = new CommandGate();
                DialogHost dialogs = DialogHost.ForCurrentThread(gate);
                shell = new ShellViewModel(new ShellEngine(world.Engine), dispatcher, TimeProvider.System, world.CatalogPath, new FakePlatform(), gate, dialogs);
                var window = new MainWindow(shell, dialogs)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -3000,
                    Top = -3000,
                    ShowActivated = false,
                };
                window.Show();

                await shell.LoadAsync(Ct);
                dispatcher.RunPending();
                await world.Engine.Queue.Drained.WaitAsync(TimeSpan.FromSeconds(60), Ct);
                dispatcher.RunPending();

                RowViewModel row = Assert.Single(shell.Rows.Rows);
                Assert.Equal("Alpha Quest", row.Name);
                Assert.Equal(Strings.Row_NeverBackedUp, row.ListText);

                shell.Rows.SelectedRow = row;
                Assert.True(shell.BackUpCommand.CanExecute(null));
                shell.BackUpCommand.Execute(null);
            });

            await world.Engine.Queue.Drained.WaitAsync(TimeSpan.FromSeconds(60), Ct);

            await host.InvokeAsync(() =>
            {
                dispatcher.RunPending();

                RowViewModel row = Assert.Single(shell!.Rows.Rows);
                Assert.Equal(Strings.RelativeTime_JustNow, row.ListText);
                Assert.True(shell.BackUpCommand.CanExecute(null));
                Assert.Null(shell.StatusText);
                Assert.Empty(host.Binding.Errors);

                foreach (Window window in Application.Current.Windows)
                    window.Close();
            });

            string archiveFolder = Path.Combine(world.BackupRoot, "alpha");
            string archive = Assert.Single(Directory.GetFiles(archiveFolder, "*.zip"));
            Assert.True(new FileInfo(archive).Length > 0);
        }
        finally
        {
            await host.InvokeAsync(() =>
            {
                foreach (Window window in Application.Current.Windows)
                    window.Close();
            });
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-254")]
    public async Task A_game_added_in_the_dialog_is_written_to_the_games_list_and_selected_in_the_list()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        Directory.CreateDirectory(world.BackupRoot);
        // Under the profile's Documents, so the stored template has to be the portable one.
        string folder = Path.Combine(world.Root, "profile", "Documents", "Beta Quest");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "slot1.sav"), "save data of beta", Ct);
        host.Binding.Clear();

        await host.InvokeAsync(async () =>
        {
            using var rig = await AddGameRig.OpenDialogAsync(world);
            Assert.Equal(Strings.AddGame_Title, Visuals.Get<TextBlock>(rig.Dialog, "DialogTitle").Text);
            Button add = rig.DialogButton("add");
            Assert.False(add.IsEnabled);

            await rig.TypeAsync("Beta Quest", folder);
            await rig.UntilAsync(() => add.IsEnabled);
            Invoke(add);
            await rig.UntilAsync(() => rig.Shell.Rows.Rows.Count == 2 && rig.Shell.FlowTask.IsCompleted);
            await rig.UntilAsync(() => world.Engine.Queue.Drained.IsCompleted);

            RowViewModel selected = Assert.IsType<RowViewModel>(rig.Shell.Rows.SelectedRow);
            Assert.Equal("Beta Quest", selected.Name);
            Assert.Equal(
                string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.AddGame_Saved), "Beta Quest"),
                rig.Shell.Snackbar.Text);
            Assert.Contains(Visuals.All(rig.Window).OfType<TextBlock>(), block => block.Text == "Beta Quest" && block.IsVisible);
            Assert.Empty(host.Binding.Errors);
        });

        using JsonDocument written = JsonDocument.Parse(await File.ReadAllTextAsync(world.CatalogPath, Ct));
        JsonElement game = Assert.Single(written.RootElement.GetProperty("games").EnumerateArray(), entry => entry.GetProperty("id").GetString() == "beta-quest");
        Assert.Equal("Beta Quest", game.GetProperty("displayName").GetString());
        string template = world.Engine.Paths.ToTemplate(folder);
        Assert.StartsWith("%DOCUMENTS%", template, StringComparison.Ordinal);
        Assert.Equal(template, game.GetProperty("saveDirTemplate").GetString());
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-254")]
    public async Task A_folder_inside_the_backup_folder_is_refused_for_a_new_game_by_the_real_engine()
    {
        using AppWorld world = AppWorld.Create(("alpha", "Alpha Quest"));
        // It exists and holds a file, so only the layout check can refuse it.
        string folder = Path.Combine(world.BackupRoot, "elsewhere");
        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, "slot1.sav"), "save data", Ct);
        string root = world.Engine.Catalog.ResolveBackupRoot(world.BackupRoot.Replace('\\', '/'), world.CatalogPath).Value!;
        host.Binding.Clear();

        await host.InvokeAsync(async () =>
        {
            using var rig = await AddGameRig.OpenDialogAsync(world);
            await rig.TypeAsync("Beta Quest", folder);

            TextBlock status = Visuals.Get<TextBlock>(rig.Dialog, "FolderStatusText");
            Assert.Equal(Messages.Describe(OperationError.Of(ErrorCode.LayoutSaveFolderInsideBackup, root)), status.Text);
            Assert.True(status.IsVisible);
            Assert.False(rig.DialogButton("add").IsEnabled);
            Assert.Empty(host.Binding.Errors);
        });
    }

    private static void Invoke(Button button) =>
        ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke)!).Invoke();

    // The shipped window over the real engine with the Add a game dialog opened from the footer button. UI thread only.
    private sealed class AddGameRig : IDisposable
    {
        private readonly ManualDispatcher _dispatcher;

        private AddGameRig(ShellViewModel shell, MainWindow window, ManualDispatcher dispatcher)
        {
            Shell = shell;
            Window = window;
            _dispatcher = dispatcher;
        }

        public ShellViewModel Shell { get; }

        public MainWindow Window { get; }

        public ShellDialog Dialog { get; private set; } = null!;

        public static async Task<AddGameRig> OpenDialogAsync(AppWorld world)
        {
            var dispatcher = new ManualDispatcher();
            var gate = new CommandGate();
            DialogHost dialogs = DialogHost.ForCurrentThread(gate);
            var shell = new ShellViewModel(new ShellEngine(world.Engine), dispatcher, TimeProvider.System, world.CatalogPath, new FakePlatform(), gate, dialogs);
            var window = new MainWindow(shell, dialogs);
            Visuals.ShowOffScreen(window);
            var rig = new AddGameRig(shell, window, dispatcher);
            try
            {
                await shell.LoadAsync(Ct);
                await rig.UntilAsync(() => shell.Rows.Rows.Count == 1 && world.Engine.Queue.Drained.IsCompleted);

                var open = Visuals.Get<Button>(window, "AddGameButton");
                Assert.True(open.IsEnabled, "Add game is off.");
                Invoke(open);
                await rig.UntilAsync(() => Visuals.All(window).OfType<ShellDialog>().Any(dialog => Visuals.Find<TextBox>(dialog, "AddGameName") is not null));
                rig.Dialog = Visuals.All(window).OfType<ShellDialog>().Single();
                return rig;
            }
            catch
            {
                rig.Dispose();
                throw;
            }
        }

        public Button DialogButton(string id) =>
            Visuals.All(Dialog).OfType<Button>().First(button => AutomationProperties.GetAutomationId(button) == "DialogButton:" + id);

        // Types into the two fields as the player does and waits for the live check of the folder.
        public async Task TypeAsync(string name, string folder)
        {
            var content = Assert.IsType<AddGameViewModel>(((DialogRequest)Dialog.DataContext).Content);
            Visuals.Get<TextBox>(Dialog, "AddGameName").Text = name;
            Assert.Equal(name, content.Name);
            Visuals.Get<TextBox>(Dialog, "FolderBox").Text = folder;
            await content.Choice.Settled;
            await UntilAsync(() => content.Choice.StatusText is not null);
        }

        public async Task UntilAsync(Func<bool> condition)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(30);
            while (!condition())
            {
                Assert.True(DateTime.UtcNow < end, "The condition did not come true in 30 seconds.");
                _dispatcher.RunPending();
                await Task.Delay(10, Ct);
            }

            _dispatcher.RunPending();
            await Visuals.SettleAsync(Window);
        }

        public void Dispose() => Window.CloseWithoutAsking();
    }
}
