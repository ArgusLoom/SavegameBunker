using System.Windows;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;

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
}
