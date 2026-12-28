using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;

namespace SavegameBunker.App.Tests.Views;

/// <summary>
/// APP-03 and APP-12: the menus and shortcuts of UI-SPEC section 8 over the real window. A menu is opened on the real
/// <see cref="ContextMenu"/> and its item is clicked, because a ContextMenu is a separate visual tree where a binding up to the
/// window can silently find nothing; the shortcut is raised as a key event with the Ctrl modifier set in the thread's key state.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class MenuAndShortcutTests(StaHost host)
{
    private const int VkApps = 0x5D;
    private const int VkF10 = 0x79;
    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkLeftShift = 0xA0;
    private const int VkLeftControl = 0xA2;

    private static readonly string[] CtrlBTargets = ["GameList", "DetailBackUpButton", "SearchBox"];

    private static readonly string[] FullNames = ["Alpha Quest", "aLPHA qUEST"];

    private static readonly string[] TabStops = ["SearchBox", "GameList", "DetailBackUpButton", "DetailMoreButton", "DetailOpenLink", "SettingsButton"];

    private static readonly DateTime Newest = new(2026, 12, 10, 18, 30, 0, DateTimeKind.Unspecified);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static FakeEngine Games(List<string> backedUp) =>
        new(("alpha", "Alpha Quest"), ("beta", "Beta Run"))
        {
            // Never backed up before and after, so a second Ctrl+B in the same test is still allowed.
            StatusResult = game => Reports.Of(StatusVerdictKind.NeverBackedUp, game: game.Value),
            DuringBackUp = (request, _) =>
            {
                lock (backedUp)
                {
                    backedUp.Add(request.Game.Value);
                }
            },
        };

    private static ListViewItem Row(WindowRig rig, string id) =>
        Visuals.All(rig.Window).OfType<ListViewItem>().First(item => item.DataContext is RowViewModel row && row.Id.Value == id);

    private static async Task UntilAsync(WindowRig rig, Func<bool> condition)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(30);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "The condition did not come true in 30 seconds.");
            rig.Ui.RunPending();
            await Task.Delay(10, Ct);
        }

        await rig.SettleAsync();
    }

    private static Task IdleAsync(WindowRig rig) => UntilAsync(rig, () => rig.Engine.Queue.Current.Kind is null);

    // Opens a menu the way ContextMenuService does: placement target set, then open.
    private static ContextMenu Open(ContextMenu menu, FrameworkElement target)
    {
        menu.PlacementTarget = target;
        menu.IsOpen = true;
        return menu;
    }

    private static MenuItem Item(ContextMenu menu, string header) =>
        menu.Items.OfType<MenuItem>().First(item => (string?)item.Header == header);

    // The route a screen reader takes: the item's own automation peer invokes it, which runs MenuItem.OnClick and so its Command with
    // its CommandParameter. WPF does the invoke after render, so the call settles the window before it returns.
    private static async Task ClickAsync(WindowRig rig, MenuItem item)
    {
        var peer = (IInvokeProvider)new MenuItemAutomationPeer(item).GetPattern(PatternInterface.Invoke)!;
        peer.Invoke();
        await rig.SettleAsync();
    }

    private static void RightClick(FrameworkElement target)
    {
        var down = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right)
        {
            RoutedEvent = Mouse.PreviewMouseDownEvent,
            Source = target,
        };
        target.RaiseEvent(down);
    }

    // WPF reads Ctrl and Shift from the thread key table, left key and right key separately, so a test sets them for one key.
    private static void WithModifiers(bool ctrl, bool shift, Action action)
    {
        byte[] keys = new byte[256];
        GetKeyboardState(keys);
        byte[] before = [.. keys];
        keys[VkControl] = keys[VkLeftControl] = ctrl ? (byte)0x80 : (byte)0;
        keys[VkShift] = keys[VkLeftShift] = shift ? (byte)0x80 : (byte)0;
        SetKeyboardState(keys);
        try
        {
            action();
        }
        finally
        {
            SetKeyboardState(before);
        }
    }

    // A key as a routed event on the element: what a shortcut sees.
    private static void Press(FrameworkElement target, Key key, bool ctrl)
    {
        PresentationSource source = PresentationSource.FromVisual(target)!;
        WithModifiers(ctrl, shift: false, () =>
        {
            foreach (RoutedEvent routed in new[] { Keyboard.KeyDownEvent, Keyboard.KeyUpEvent })
            {
                target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, Environment.TickCount, key) { RoutedEvent = routed, Source = target });
            }
        });
    }

    // A key as the window message the system sends to the focused window. The menu key is turned into a context menu by the framework
    // from the message, not from the routed event, so only the message reaches that code.
    private static void SendNativeKey(Window window, int virtualKey, bool system, bool shift)
    {
        nint hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        WithModifiers(ctrl: false, shift, () =>
        {
            SendMessage(hwnd, system ? 0x104 : 0x100, virtualKey, 0x00010001);
            SendMessage(hwnd, system ? 0x105 : 0x101, virtualKey, unchecked((nint)0xC0010001));
        });
    }

    // The Ctrl state WPF reads is the thread key table; a test sets it for the length of one key event. Only a test needs this call.
#pragma warning disable SYSLIB1054, CA5392 // LibraryImport needs unsafe code, which this project does not allow; two calls do not justify it.
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetKeyboardState(byte[] keyState);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetKeyboardState(byte[] keyState);

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint hwnd, int message, nint wParam, nint lParam);
#pragma warning restore SYSLIB1054, CA5392

    [Fact]
    [Trait("Behavior", "BHV-UI-144")]
    public async Task A_right_click_on_an_unselected_row_selects_it_and_its_menu_backs_that_game_up()
    {
        List<string> backedUp = [];
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games(backedUp));
            rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
            await rig.SettleAsync();

            ListViewItem beta = Row(rig, "beta");
            RightClick(beta);
            Assert.Equal(GameId.Create("beta"), rig.Shell.Rows.SelectedGameId);

            ContextMenu menu = Open(beta.ContextMenu!, beta);
            await ClickAsync(rig, Item(menu, Strings.Menu_BackUp));
            await UntilAsync(rig, () => backedUp.Count == 1);
            Assert.Equal(["beta"], backedUp);
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-144")]
    public async Task A_menu_acts_on_the_game_it_was_opened_for_and_Ctrl_B_on_the_selection()
    {
        List<string> backedUp = [];
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games(backedUp));
            rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
            await rig.SettleAsync();

            ContextMenu menu = Open(Row(rig, "alpha").ContextMenu!, Row(rig, "alpha"));
            rig.Shell.Rows.SelectOnly(GameId.Create("beta")!);
            await rig.SettleAsync();

            await ClickAsync(rig, Item(menu, Strings.Menu_BackUp));
            await UntilAsync(rig, () => backedUp.Count == 1);
            await IdleAsync(rig);

            Press(Visuals.Get<FrameworkElement>(rig.Window, "SearchBox"), Key.B, ctrl: true);
            await UntilAsync(rig, () => backedUp.Count == 2);
            Assert.Equal(["alpha", "beta"], backedUp);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-UI-304")]
    public async Task A_game_that_changes_its_group_right_after_a_key_in_the_list_stays_selected(bool several)
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games([]));
            GameId alpha = GameId.Create("alpha")!;
            GameId[] expected = several ? [alpha, GameId.Create("beta")!] : [alpha];
            rig.Shell.Rows.SetSelection(expected, alpha);
            await rig.SettleAsync();

            // The key and the new state arrive before the dispatcher is idle again, as with Ctrl+B and a backup that takes no time.
            ListViewItem row = Row(rig, "alpha");
            row.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(row)!, 0, Key.B) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            rig.Shell.Rows.Complete(alpha, StatusChecked.Of(Reports.Of(StatusVerdictKind.UpToDate, game: "alpha")));
            await rig.SettleAsync();

            Assert.Equal(GameGroup.BackedUp, rig.Shell.Rows.Find(alpha)!.Group);
            Assert.Equal(alpha, rig.Shell.Rows.SelectedGameId);
            Assert.Equal(expected.ToHashSet(), rig.Shell.Rows.SelectedIds.ToHashSet());
            Assert.Equal(expected.ToHashSet(), Visuals.Get<ListView>(rig.Window, "GameList").SelectedItems.OfType<RowViewModel>().Select(row => row.Id).ToHashSet());
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-304")]
    public async Task Typing_the_start_of_a_name_in_the_list_selects_that_game()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games([]));
            rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
            await rig.SettleAsync();

            // The system sends the text of a key after the key itself, as an input of its own.
            TextCompositionManager.StartComposition(new TextComposition(InputManager.Current, Row(rig, "alpha"), "b"));
            await rig.SettleAsync();

            Assert.Equal("beta", rig.Shell.Rows.SelectedGameId?.Value);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-145")]
    public async Task Ctrl_B_works_with_the_focus_in_the_list_the_detail_pane_and_the_search_box()
    {
        List<string> backedUp = [];
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games(backedUp));
            rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
            await rig.SettleAsync();

            int expected = 0;
            foreach (string name in CtrlBTargets)
            {
                Press(Visuals.Get<FrameworkElement>(rig.Window, name), Key.B, ctrl: true);
                expected++;
                await UntilAsync(rig, () => backedUp.Count == expected);
                await IdleAsync(rig);
            }

            // Without Ctrl the key starts nothing.
            Press(Visuals.Get<FrameworkElement>(rig.Window, "GameList"), Key.B, ctrl: false);
            await rig.SettleAsync();
            Assert.Equal(3, backedUp.Count);
        });
    }

    // Three games that can be backed up and restored again and again. "gam" lets only Gamma Ray through.
    private static FakeEngine Restorable(List<string> backedUp)
    {
        FakeEngine engine = Games(backedUp);
        engine.SetGames(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("gamma", "Gamma Ray"));
        engine.StatusResult = game => Reports.Of(StatusVerdictKind.Changed, newest: Newest, game: game.Value);
        engine.Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Newest)]);
        return engine;
    }

    private static void Search(WindowRig rig, string text) => Visuals.Get<TextBox>(rig.Window, "SearchBox").Text = text;

    // Ctrl+B, then the backup it starts.
    private static async Task CtrlBBacksUpAsync(WindowRig rig, string place, List<string> backedUp, string game)
    {
        int before = backedUp.Count;
        Press(Visuals.Get<FrameworkElement>(rig.Window, place), Key.B, ctrl: true);
        await UntilAsync(rig, () => backedUp.Count == before + 1);
        await IdleAsync(rig);
        Assert.Equal(game, backedUp[^1]);
    }

    // Ctrl+R, the question it asks, and Cancel as the answer.
    private static async Task CtrlRAsksAsync(WindowRig rig, string place, string gameName, string game)
    {
        int before = rig.Engine.RestoreLog.Count;
        Press(Visuals.Get<FrameworkElement>(rig.Window, place), Key.R, ctrl: true);
        await UntilAsync(rig, () => Visuals.All(rig.Window).OfType<ShellDialog>().Any(shown => shown.IsLoaded));
        ShellDialog dialog = Visuals.All(rig.Window).OfType<ShellDialog>().Single();
        Assert.Contains(gameName, Assert.IsType<DialogRequest>(dialog.DataContext).Title, StringComparison.Ordinal);
        Assert.Equal(before + 1, rig.Engine.RestoreLog.Count);
        Assert.StartsWith(game + ":", rig.Engine.RestoreLog[^1], StringComparison.Ordinal);
        Button cancel = Visuals.All(dialog).OfType<Button>().First(button => AutomationProperties.GetAutomationId(button) == "DialogButton:cancel");
        ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(cancel).GetPattern(PatternInterface.Invoke)!).Invoke();
        await UntilAsync(rig, () => !Visuals.All(rig.Window).OfType<ShellDialog>().Any());
        await IdleAsync(rig);
    }

    // Both shortcuts from every place, and nothing comes of them: no operation in the queue, no backup, no restore, no question.
    private static async Task ShortcutsStartNothingAsync(WindowRig rig, List<string> backedUp)
    {
        long version = rig.Engine.Queue.Current.Version;
        int backups = backedUp.Count;
        int restores = rig.Engine.RestoreLog.Count;
        foreach (string place in CtrlBTargets)
        {
            // The detail pane shows no button without a focused game; the window itself stands for it.
            FrameworkElement target = Visuals.Find<FrameworkElement>(rig.Window, place) is { IsVisible: true } shown ? shown : rig.Window;
            Press(target, Key.B, ctrl: true);
            Press(target, Key.R, ctrl: true);
        }

        await rig.Shell.RestoreListTask.WaitAsync(TimeSpan.FromSeconds(30), Ct);
        await rig.SettleAsync();
        Assert.Equal(version, rig.Engine.Queue.Current.Version);
        Assert.Equal(backups, backedUp.Count);
        Assert.Equal(restores, rig.Engine.RestoreLog.Count);
        Assert.Empty(Visuals.All(rig.Window).OfType<ShellDialog>());
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-145")]
    public async Task Ctrl_R_works_with_the_focus_in_the_list_the_detail_pane_and_the_search_box()
    {
        List<string> backedUp = [];
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Restorable(backedUp));
            rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
            await rig.SettleAsync();

            foreach (string place in CtrlBTargets)
            {
                await CtrlRAsksAsync(rig, place, "Alpha Quest", "alpha");
            }

            Assert.Empty(backedUp);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-299")]
    public async Task After_a_search_hides_the_focused_game_no_shortcut_starts_anything_also_after_the_search_is_cleared()
    {
        List<string> backedUp = [];
        host.Binding.Clear();
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Restorable(backedUp));
            GameId alpha = GameId.Create("alpha")!;
            rig.Shell.Rows.SelectOnly(alpha);
            await rig.SettleAsync();

            // Another game stays in the list, and it does not take the place of the hidden one.
            Search(rig, "gam");
            await rig.SettleAsync();
            Assert.Null(rig.Shell.Rows.SelectedRow);
            await ShortcutsStartNothingAsync(rig, backedUp);

            // Cleared, the search brings the game back into the list but not back into the selection.
            Search(rig, "");
            await rig.SettleAsync();
            Assert.Null(rig.Shell.Rows.SelectedGameId);
            Assert.Empty(Visuals.Get<ListView>(rig.Window, "GameList").SelectedItems.Cast<object>());
            await ShortcutsStartNothingAsync(rig, backedUp);

            // The keys do reach the commands in this window: a game chosen again is backed up.
            rig.Shell.Rows.SelectOnly(alpha);
            await rig.SettleAsync();
            await CtrlBBacksUpAsync(rig, "SearchBox", backedUp, "alpha");
            Assert.Empty(host.Binding.Errors);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-299")]
    public async Task A_hidden_focused_game_leaves_the_shortcuts_without_a_target_although_another_ticked_game_is_in_view()
    {
        List<string> backedUp = [];
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Restorable(backedUp));
            GameId alpha = GameId.Create("alpha")!;
            GameId beta = GameId.Create("beta")!;
            rig.Shell.Rows.SetSelection([alpha, beta], alpha);
            await rig.SettleAsync();

            Search(rig, "beta");
            await rig.SettleAsync();
            var list = Visuals.Get<ListView>(rig.Window, "GameList");
            Assert.Equal("beta", Assert.IsType<RowViewModel>(Assert.Single(list.SelectedItems.Cast<object>())).Id.Value);
            Assert.Null(rig.Shell.Rows.SelectedRow);
            await ShortcutsStartNothingAsync(rig, backedUp);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-300")]
    public async Task A_search_for_the_full_name_keeps_the_game_and_without_a_target_no_shortcut_starts_anything()
    {
        List<string> backedUp = [];
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Restorable(backedUp));
            GameId alpha = GameId.Create("alpha")!;
            rig.Shell.Rows.SelectOnly(alpha);
            await rig.SettleAsync();

            foreach (string text in FullNames)
            {
                Search(rig, text);
                await rig.SettleAsync();
                Assert.Equal(alpha, rig.Shell.Rows.SelectedRow?.Id);
                await CtrlBBacksUpAsync(rig, "SearchBox", backedUp, "alpha");
                await CtrlRAsksAsync(rig, "SearchBox", "Alpha Quest", "alpha");
            }

            // A search that matches nothing.
            Search(rig, "no such game");
            await rig.SettleAsync();
            Assert.True(rig.Shell.Rows.HasNoMatch);
            await ShortcutsStartNothingAsync(rig, backedUp);

            // Every game in view and none selected.
            Search(rig, "");
            await rig.SettleAsync();
            Assert.Equal(3, rig.Shell.Rows.Rows.Count);
            Assert.Null(rig.Shell.Rows.SelectedRow);
            await ShortcutsStartNothingAsync(rig, backedUp);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-299")]
    public async Task A_game_that_a_new_list_renames_out_of_the_search_is_not_selected_again_when_the_search_is_cleared()
    {
        List<string> backedUp = [];
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Restorable(backedUp);
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
            await rig.SettleAsync();
            Search(rig, "quest");
            await rig.SettleAsync();

            // The games list was edited outside and read again: the selected game no longer matches the search.
            engine.SetGames(("alpha", "Alpha Saga"), ("beta", "Beta Run"), ("gamma", "Gamma Ray"));
            rig.Shell.RefreshCommand.Execute(null);
            await rig.Shell.RefreshTask.WaitAsync(TimeSpan.FromSeconds(30), Ct);
            await rig.UntilAsync(() => rig.Shell.Rows.Find(GameId.Create("alpha")!)!.Name == "Alpha Saga");
            await IdleAsync(rig);
            await ShortcutsStartNothingAsync(rig, backedUp);

            Search(rig, "");
            await rig.SettleAsync();
            Assert.Null(rig.Shell.Rows.SelectedGameId);
            await ShortcutsStartNothingAsync(rig, backedUp);
        });
    }

    // What the framework does when the right button goes up over an element. It looks for the element under the real pointer, which a
    // test must not move, so the test calls the framework's own step after that by its internal name.
    private static void OpenByRightClick(FrameworkElement target)
    {
        const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        object service = typeof(FrameworkElement).GetProperty("PopupControlService", Any)!.GetValue(null)!;
        MethodInfo open = service.GetType().GetMethods(Any).Single(method => method.Name == "RaiseContextMenuOpeningEvent" && method.GetParameters().Length == 4);
        open.Invoke(service, [target, target.ActualWidth / 4, target.ActualHeight / 4, true]);
    }

    [Theory]
    [InlineData("SettingsButton", PlacementMode.Top)]
    [InlineData("DetailMoreButton", PlacementMode.Bottom)]
    [Trait("Behavior", "BHV-UI-312")]
    public async Task A_menu_button_opens_its_menu_at_the_same_place_for_both_mouse_buttons(string name, PlacementMode place)
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games([]));
            rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
            await rig.SettleAsync();
            Button button = Visuals.Get<Button>(rig.Window, name);
            ContextMenu menu = button.ContextMenu!;

            async Task<Point> OpenedAtAsync(Action click)
            {
                click();
                await rig.SettleAsync();
                Assert.True(menu.IsOpen);
                Assert.Same(button, menu.PlacementTarget);
                Assert.Equal(place, menu.Placement);
                Point at = menu.PointToScreen(default);
                menu.IsOpen = false;
                await rig.SettleAsync();
                return at;
            }

            // The right button comes first: a left click leaves its place on the menu.
            Point right = await OpenedAtAsync(() => OpenByRightClick(button));
            Point left = await OpenedAtAsync(() => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button)));
            Point rightAgain = await OpenedAtAsync(() => OpenByRightClick(button));

            Assert.Equal(left, right);
            Assert.Equal(left, rightAgain);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-145")]
    public async Task Shift_F10_and_the_Menu_key_open_the_menu_of_the_selected_game()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games([]));
            rig.Shell.Rows.SelectOnly(GameId.Create("beta")!);
            await rig.SettleAsync();

            ListViewItem beta = Row(rig, "beta");
            Assert.True(beta.Focus());

            SendNativeKey(rig.Window, VkApps, system: false, shift: false);
            Assert.True(beta.ContextMenu!.IsOpen);
            Assert.Same(beta, beta.ContextMenu.PlacementTarget);
            beta.ContextMenu.IsOpen = false;
            await rig.SettleAsync();
            Assert.True(beta.Focus());

            SendNativeKey(rig.Window, VkF10, system: true, shift: true);
            await rig.SettleAsync();
            Assert.True(beta.ContextMenu.IsOpen);
            Assert.Same(beta, beta.ContextMenu.PlacementTarget);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-146")]
    public async Task While_a_backup_runs_every_item_that_starts_something_is_disabled_also_in_an_open_menu()
    {
        List<string> backedUp = [];
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games(backedUp);
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
            await rig.SettleAsync();

            ContextMenu rowMenu = Open(Row(rig, "alpha").ContextMenu!, Row(rig, "alpha"));
            Button settings = Visuals.Get<Button>(rig.Window, "SettingsButton");
            ContextMenu settingsMenu = Open(settings.ContextMenu!, settings);
            Assert.True(Item(rowMenu, Strings.Menu_BackUp).IsEnabled);
            Assert.True(Item(settingsMenu, Strings.Menu_Refresh).IsEnabled);

            FakeEngine.Gate hold = engine.Hold();
            rig.Shell.BackUpCommand.Execute(null);
            await hold.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
            await rig.SettleAsync();

            Assert.False(Item(rowMenu, Strings.Menu_BackUp).IsEnabled);
            Assert.False(Item(settingsMenu, Strings.Menu_Refresh).IsEnabled);

            // Opening a folder starts no operation, so it stays available.
            Assert.True(Item(rowMenu, Strings.Menu_OpenSaveFolder).IsEnabled);
            hold.Release();
            await IdleAsync(rig);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-278")]
    public async Task Remove_from_list_is_on_without_a_tooltip_and_off_while_something_runs_or_a_dialog_is_open()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games([]);
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
            await rig.SettleAsync();

            ContextMenu rowMenu = Open(Row(rig, "alpha").ContextMenu!, Row(rig, "alpha"));
            Button more = Visuals.Get<Button>(rig.Window, "DetailMoreButton");
            ContextMenu moreMenu = Open(more.ContextMenu!, more);
            foreach (ContextMenu menu in new[] { rowMenu, moreMenu })
            {
                Assert.True(Item(menu, Strings.Menu_RemoveFromList).IsEnabled);
                Assert.Null(Item(menu, Strings.Menu_RemoveFromList).ToolTip);
            }

            FakeEngine.Gate hold = engine.Hold();
            rig.Shell.BackUpCommand.Execute(null);
            await hold.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
            await rig.SettleAsync();
            Assert.False(Item(rowMenu, Strings.Menu_RemoveFromList).IsEnabled);
            Assert.False(Item(moreMenu, Strings.Menu_RemoveFromList).IsEnabled);
            hold.Release();
            await IdleAsync(rig);

            Assert.True(Item(rowMenu, Strings.Menu_RemoveFromList).IsEnabled);
            rig.Shell.AboutCommand.Execute(null);
            await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any());
            Assert.False(Item(rowMenu, Strings.Menu_RemoveFromList).IsEnabled);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-275")]
    public async Task A_right_click_on_a_ticked_game_that_is_not_the_focused_one_removes_it_and_keeps_the_focus()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games([]);
            engine.SetGames(("alpha", "Alpha Quest"), ("beta", "Beta Run"), ("gamma", "Gamma Ray"));
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            GameId alpha = GameId.Create("alpha")!;
            GameId beta = GameId.Create("beta")!;
            GameId gamma = GameId.Create("gamma")!;
            rig.Shell.Rows.SetSelection([alpha, beta, gamma], gamma);
            await rig.SettleAsync();

            RightClick(Row(rig, "alpha"));
            await RemoveThroughMenuAsync(rig, "alpha");

            var list = Visuals.Get<ListView>(rig.Window, "GameList");
            Assert.Equal(["beta", "gamma"], list.SelectedItems.Cast<RowViewModel>().Select(row => row.Id.Value).Order());
            Assert.Equal(gamma, rig.Shell.Rows.SelectedGameId);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-274")]
    public async Task A_right_click_removal_leaves_the_next_game_selected_in_the_list()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games([]);
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            rig.Shell.Rows.SelectOnly(GameId.Create("beta")!);
            await rig.SettleAsync();

            RightClick(Row(rig, "alpha"));
            await RemoveThroughMenuAsync(rig, "alpha");

            var list = Visuals.Get<ListView>(rig.Window, "GameList");
            Assert.Equal("beta", Assert.IsType<RowViewModel>(Assert.Single(list.SelectedItems.Cast<object>())).Id.Value);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-276")]
    public async Task Removing_the_last_game_shows_the_first_run_window()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games([]);
            engine.SetGames(("alpha", "Alpha Quest"));
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            var firstRun = Visuals.Get<FrameworkElement>(rig.Window, "FirstRun");
            Assert.False(firstRun.IsVisible);

            await RemoveThroughMenuAsync(rig, "alpha");

            Assert.True(firstRun.IsVisible);
            Assert.DoesNotContain(Visuals.All(rig.Window).OfType<ListViewItem>(), item => item.IsVisible);
            Assert.Null(rig.Shell.StatusText);
        });
    }

    // Opens the row's menu, chooses Remove from list, confirms in the dialog and waits until the game is gone.
    private static async Task RemoveThroughMenuAsync(WindowRig rig, string id)
    {
        ContextMenu menu = Open(Row(rig, id).ContextMenu!, Row(rig, id));
        await rig.SettleAsync();
        await ClickAsync(rig, Item(menu, Strings.Menu_RemoveFromList));
        menu.IsOpen = false;
        await UntilAsync(rig, () => Visuals.All(rig.Window).OfType<ShellDialog>().Any(dialog => dialog.IsLoaded));
        Button confirm = Visuals.All(rig.Window).OfType<Button>().First(button => AutomationProperties.GetAutomationId(button) == "DialogButton:remove");
        ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(confirm).GetPattern(PatternInterface.Invoke)!).Invoke();
        await UntilAsync(rig, () => rig.Shell.FlowTask.IsCompleted && rig.Shell.Rows.Find(GameId.Create(id)!) is null);
        await IdleAsync(rig);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-151")]
    public async Task The_row_menu_and_the_more_menu_both_offer_Back_up_anyway()
    {
        List<EnsureBackupOptions> options = [];
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games([]);
            engine.DuringBackUp = (request, _) =>
            {
                lock (options)
                {
                    options.Add(request.Options);
                }
            };
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
            await rig.SettleAsync();

            ContextMenu rowMenu = Open(Row(rig, "alpha").ContextMenu!, Row(rig, "alpha"));
            Button more = Visuals.Get<Button>(rig.Window, "DetailMoreButton");
            ContextMenu moreMenu = Open(more.ContextMenu!, more);
            Assert.True(Item(rowMenu, Strings.Menu_BackUpAnyway).IsEnabled);
            Assert.True(Item(moreMenu, Strings.Menu_BackUpAnyway).IsEnabled);

            await ClickAsync(rig, Item(moreMenu, Strings.Menu_BackUpAnyway));
            await UntilAsync(rig, () => options.Count == 1);
            await IdleAsync(rig);
            Assert.Equal([EnsureBackupOptions.ForBackupAnyway], options);

            // Like Back up, it is off while something runs, also in a menu that is already open.
            FakeEngine.Gate hold = engine.Hold();
            rig.Shell.BackUpCommand.Execute(null);
            await hold.Entered.Task.WaitAsync(TimeSpan.FromSeconds(30), Ct);
            await rig.SettleAsync();
            Assert.False(Item(rowMenu, Strings.Menu_BackUpAnyway).IsEnabled);
            Assert.False(Item(moreMenu, Strings.Menu_BackUpAnyway).IsEnabled);
            hold.Release();
            await IdleAsync(rig);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-235")]
    public async Task While_a_dialog_is_open_no_shortcut_and_no_menu_command_starts_anything_over_an_idle_queue()
    {
        List<string> backedUp = [];
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games(backedUp));
            rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
            await rig.SettleAsync();
            ContextMenu rowMenu = Open(Row(rig, "alpha").ContextMenu!, Row(rig, "alpha"));
            Assert.Equal(QueuePhase.Idle, rig.Engine.Queue.Current.Phase);
            long version = rig.Engine.Queue.Current.Version;

            DialogRequest request = new("Restore Alpha Quest?", DialogSeverity.Warning, ["Your current saves are backed up first."], [new DialogButton("cancel", "Cancel", IsDefault: true, IsDismiss: true)]);
            Task<string> asked = rig.Dialogs.ShowAsync(request, Ct);
            await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any());
            FrameworkElement inDialog = Visuals.Get<FrameworkElement>(rig.Window, "DialogBody");

            // From inside the dialog and from the window itself, which is where a key lands when the focus is not in the dialog.
            Press(inDialog, Key.B, ctrl: true);
            Press(rig.Window, Key.B, ctrl: true);
            await rig.SettleAsync();

            Assert.Equal(version, rig.Engine.Queue.Current.Version);
            Assert.Empty(backedUp);
            Assert.False(rig.Shell.BackUpCommand.CanExecute(null));
            Assert.False(Item(rowMenu, Strings.Menu_BackUp).IsEnabled);

            Button cancel = Visuals.All(rig.Window).OfType<Button>().First(button => AutomationProperties.GetAutomationId(button) == "DialogButton:cancel");
            ((IInvokeProvider)UIElementAutomationPeer.CreatePeerForElement(cancel).GetPattern(PatternInterface.Invoke)!).Invoke();
            Assert.Equal("cancel", await asked.WaitAsync(TimeSpan.FromSeconds(30), Ct));

            // A flow that starts a backup right after the answer gets it started, and so does the shortcut.
            Assert.True(rig.Shell.BackUpCommand.CanExecute(null));
            Press(Visuals.Get<FrameworkElement>(rig.Window, "SearchBox"), Key.B, ctrl: true);
            await UntilAsync(rig, () => backedUp.Count == 1);
            Assert.Equal(["alpha"], backedUp);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-147")]
    public async Task Open_save_folder_passes_the_resolved_folder_and_a_missing_one_says_so()
    {
        await host.InvokeAsync(async () =>
        {
            var platform = new FakePlatform();
            using WindowRig rig = await WindowRig.OpenAsync(Games([]), platform: platform);
            rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
            await rig.SettleAsync();

            ContextMenu menu = Open(Row(rig, "alpha").ContextMenu!, Row(rig, "alpha"));
            await ClickAsync(rig, Item(menu, Strings.Menu_OpenSaveFolder));
            await rig.Shell.OpenTask;
            Assert.Equal(["C:/fake/saves/alpha"], platform.OpenedFolders);
            rig.Ui.RunPending();
            Assert.Null(rig.Shell.StatusText);

            platform.FolderResult = new OpenResult(OpenOutcome.NotFound);
            await ClickAsync(rig, Item(menu, Strings.Menu_OpenSaveFolder));
            await rig.Shell.OpenTask;
            rig.Ui.RunPending();
            Assert.Equal("Can't find this game's save folder.", rig.Shell.StatusText);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-147")]
    public async Task Open_games_list_says_what_happened_in_four_different_ways()
    {
        await host.InvokeAsync(async () =>
        {
            var platform = new FakePlatform();
            using WindowRig rig = await WindowRig.OpenAsync(Games([]), platform: platform);
            Button settings = Visuals.Get<Button>(rig.Window, "SettingsButton");
            ContextMenu menu = Open(settings.ContextMenu!, settings);

            async Task<string?> RunAsync(OpenResult result)
            {
                platform.EditorResult = result;
                await ClickAsync(rig, Item(menu, Strings.Menu_OpenGamesList));
                await rig.Shell.OpenTask;
                rig.Ui.RunPending();
                return rig.Shell.StatusText;
            }

            Assert.Null(await RunAsync(new OpenResult(OpenOutcome.Opened)));
            Assert.Equal(["C:/fake/games.json"], platform.OpenedLists);
            // Not a failure, so it is a message and not the red text of the status bar.
            Assert.Null(await RunAsync(new OpenResult(OpenOutcome.OpenedInExplorer)));
            Assert.Equal("No editor is set up for this file type — opened C:/fake/games.json in Explorer.", rig.Shell.Snackbar.Text);
            Assert.Equal("That path doesn't exist.", await RunAsync(new OpenResult(OpenOutcome.NotFound)));
            Assert.Equal("Couldn't open C:/fake/games.json: access denied", await RunAsync(new OpenResult(OpenOutcome.Failed, "access denied")));
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-147")]
    public async Task Refresh_reads_the_list_again_and_keeps_the_selection()
    {
        await host.InvokeAsync(async () =>
        {
            FakeEngine engine = Games([]);
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            rig.Shell.Rows.SelectOnly(GameId.Create("beta")!);
            await rig.SettleAsync();
            int before = engine.CheckCalls("alpha");

            Button settings = Visuals.Get<Button>(rig.Window, "SettingsButton");
            await ClickAsync(rig, Item(Open(settings.ContextMenu!, settings), Strings.Menu_Refresh));
            await rig.Shell.RefreshTask;
            await UntilAsync(rig, () => engine.CheckCalls("alpha") > before);
            await IdleAsync(rig);

            Assert.Equal(GameId.Create("beta"), rig.Shell.Rows.SelectedGameId);
            Assert.Equal(2, rig.Shell.Rows.Rows.Count);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-145")]
    public async Task Tab_visits_the_search_box_the_list_the_detail_pane_and_then_the_status_bar()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games([]));
            rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
            await rig.SettleAsync();

            // A plain list only holds its items; as a stop of its own it takes a Tab press and shows nothing.
            Assert.DoesNotContain(Visuals.All(rig.Window), element => element.GetType() == typeof(ItemsControl) && ((ItemsControl)element).Focusable);

            // Document order is Tab order here: nothing sets a TabIndex, and the list is one stop, at its selected row.
            string[] visited =
            [
                .. Visuals.All(rig.Window)
                    .OfType<FrameworkElement>()
                    .Where(element => element.IsVisible && element.IsEnabled && (element is ListViewItem { IsSelected: true } || element is not (ListViewItem or Control { IsTabStop: false })))
                    .Select(element => element is ListViewItem ? "GameList" : element.Name)
                    .Where(name => TabStops.Contains(name, StringComparer.Ordinal)),
            ];
            Assert.Equal(TabStops, visited);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-147")]
    public void The_platform_opens_a_folder_and_a_json_file_and_only_shows_any_other_file()
    {
        string folder = Path.Combine(Path.GetTempPath(), "sgb-shell-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string json = Path.Combine(folder, "games.JSON");
            string exe = Path.Combine(folder, "tool.exe");
            File.WriteAllText(json, "{}");
            File.WriteAllText(exe, "x");

            Assert.Equal(ShellPlatform.PathKind.Folder, ShellPlatform.Classify(folder));
            Assert.Equal(ShellPlatform.PathKind.JsonFile, ShellPlatform.Classify(json));
            Assert.Equal(ShellPlatform.PathKind.OtherFile, ShellPlatform.Classify(exe));
            Assert.Equal(ShellPlatform.PathKind.Missing, ShellPlatform.Classify(Path.Combine(folder, "none.json")));
            Assert.Equal(ShellPlatform.PathKind.Missing, ShellPlatform.Classify(""));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-328")]
    public async Task A_screen_reader_or_voice_control_can_select_a_game()
    {
        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Games([]));
            rig.Shell.Rows.SelectOnly(GameId.Create("alpha")!);
            await rig.SettleAsync();
            ListView list = Visuals.Get<ListView>(rig.Window, "GameList");
            var peer = (System.Windows.Automation.Peers.ItemsControlAutomationPeer)System.Windows.Automation.Peers.UIElementAutomationPeer.CreatePeerForElement(list);
            var item = new System.Windows.Automation.Peers.ListBoxItemAutomationPeer(rig.Shell.Rows.Find(GameId.Create("beta")!)!, (System.Windows.Automation.Peers.SelectorAutomationPeer)peer);

            ((System.Windows.Automation.Provider.ISelectionItemProvider)item).Select();
            await rig.SettleAsync();

            Assert.Equal("beta", rig.Shell.Rows.SelectedGameId?.Value);
            Assert.Equal("beta", Assert.Single(list.SelectedItems.OfType<RowViewModel>()).Id.Value);
        });
    }
}
