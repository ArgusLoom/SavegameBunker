using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Operations;

namespace SavegameBunker.App.Tests.Views;

/// <summary>
/// The theme switch of the Settings menu (UI-SPEC section 7, D-01): the choice, what it does to the real window and that it lasts for
/// the run only. The theme is global to the test process, so every test that changes it puts it back.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class ThemeSwitchTests(StaHost host)
{
    private static bool[] Flags(ThemeSwitcher theme) => [theme.IsFollow, theme.IsLight, theme.IsDark];

    [Fact]
    [Trait("Behavior", "BHV-UI-294")]
    public void A_new_run_follows_Windows_and_each_command_sets_its_choice_and_its_check()
    {
        var theme = new ThemeSwitcher(new CommandGate());

        Assert.Equal(ThemeChoice.FollowWindows, theme.Choice);
        Assert.Equal([true, false, false], Flags(theme));

        theme.LightCommand.Execute(null);
        Assert.Equal(ThemeChoice.Light, theme.Choice);
        Assert.Equal([false, true, false], Flags(theme));

        theme.DarkCommand.Execute(null);
        Assert.Equal(ThemeChoice.Dark, theme.Choice);
        Assert.Equal([false, false, true], Flags(theme));

        theme.FollowCommand.Execute(null);
        Assert.Equal(ThemeChoice.FollowWindows, theme.Choice);
        Assert.Equal([true, false, false], Flags(theme));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-294")]
    public void The_theme_stays_usable_while_a_backup_runs_and_is_off_while_a_dialog_is_open()
    {
        FakeEngine engine = new(("alpha", "Alpha Quest"));
        using ShellViewModel shell = ShellRig.Create(engine, new ManualDispatcher(), TimeProvider.System, "C:/fake/games.json");
        var gate = shell.Gate;
        var theme = shell.Theme;

        gate.Refresh(new OperationState(1, null, OperationKind.Backup, QueuePhase.Running, null, false, TimeProvider.System.GetUtcNow()));
        Assert.True(theme.FollowCommand.CanExecute(null) && theme.LightCommand.CanExecute(null) && theme.DarkCommand.CanExecute(null));

        gate.SetDialogOpen(true);
        Assert.False(theme.FollowCommand.CanExecute(null) || theme.LightCommand.CanExecute(null) || theme.DarkCommand.CanExecute(null));

        gate.SetDialogOpen(false);
        Assert.True(theme.DarkCommand.CanExecute(null));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-294")]
    public async Task A_click_on_an_entry_checks_it_alone_and_a_click_on_the_checked_one_leaves_it_checked()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")));
            var settings = Visuals.Get<Wpf.Ui.Controls.Button>(rig.Window, "SettingsButton");
            ContextMenu menu = settings.ContextMenu!;
            menu.PlacementTarget = settings;
            menu.IsOpen = true;
            await rig.SettleAsync();
            string[] headers = [Strings.Menu_ThemeFollow, Strings.Menu_ThemeLight, Strings.Menu_ThemeDark];
            MenuItem[] items = [.. menu.Items.OfType<MenuItem>().Where(item => headers.Contains((string)item.Header))];

            async Task ClickAsync(MenuItem item)
            {
                ((IInvokeProvider)new MenuItemAutomationPeer(item).GetPattern(PatternInterface.Invoke)!).Invoke();
                await rig.SettleAsync();
            }

            try
            {
                await ClickAsync(items[2]);
                Assert.Equal(ThemeChoice.Dark, rig.Shell.Theme.Choice);
                Assert.Equal([false, false, true], items.Select(item => item.IsChecked));

                await ClickAsync(items[2]);
                Assert.Equal([false, false, true], items.Select(item => item.IsChecked));

                await ClickAsync(items[0]);
                Assert.Equal(ThemeChoice.FollowWindows, rig.Shell.Theme.Choice);
                Assert.Equal([true, false, false], items.Select(item => item.IsChecked));
            }
            finally
            {
                rig.Shell.Theme.FollowCommand.Execute(null);
                menu.IsOpen = false;
            }
        });
    }
}
