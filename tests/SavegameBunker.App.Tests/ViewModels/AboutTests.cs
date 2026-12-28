using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Platform;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Logging;
using CommunityToolkit.Mvvm.Input;
using Wpf.Ui.Appearance;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-10, UI-SPEC sections 7 and 9: About and the log folder. About names the product, the assembly version the title bar shows, the build
/// date and the sentence, and opens the log folder and the user guide (APP-13); the Settings menu holds every entry of section 7 and every entry is on.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class AboutTests(StaHost host)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static GuideOpen Guide() => new(OpenOutcome.Opened, Online: false);

    private static string Failed(string detail) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.About_GuideFailed), detail);

    private static bool Copy(string text) => true;

    private static string Text(string format, string value) => string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(format), value);

    [Fact]
    [Trait("Behavior", "BHV-UI-226")]
    public void The_line_under_the_name_holds_the_version_the_build_date_and_the_copyright()
    {
        var about = new AboutViewModel("2.0", "9 Dec 2026", () => { }, Guide, Copy);

        Assert.Equal("Version 2.0 · Built 9 Dec 2026 · © 2026 ArgusLoom", about.MetaLine);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-226")]
    public void A_part_that_is_unknown_is_left_out_with_its_separator()
    {
        Assert.Equal("Version 2.0 · © 2026 ArgusLoom", new AboutViewModel("2.0", null, () => { }, Guide, Copy).MetaLine);
        Assert.Equal("Built 9 Dec 2026 · © 2026 ArgusLoom", new AboutViewModel(null, "9 Dec 2026", () => { }, Guide, Copy).MetaLine);
        Assert.Equal("© 2026 ArgusLoom", new AboutViewModel(" ", " ", () => { }, Guide, Copy).MetaLine);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-320")]
    public void Copy_version_copies_product_build_and_Windows_and_says_whether_it_worked()
    {
        List<string> copied = [];
        bool works = true;
        var about = new AboutViewModel("2.0", "9 Dec 2026", () => { }, Guide, text =>
        {
            copied.Add(text);
            return works;
        });

        about.CopyVersionCommand.Execute(null);

        string expected = "SavegameBunker 2.0 · Built 9 Dec 2026 · " + Environment.OSVersion.VersionString;
        Assert.Equal([expected], copied);
        Assert.Equal(Strings.About_Copied, about.Status);
        Assert.False(about.StatusIsError);

        works = false;
        about.CopyVersionCommand.Execute(null);

        Assert.Equal(Strings.About_CopyFailed, about.Status);
        Assert.True(about.StatusIsError);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-226")]
    public void The_version_is_the_assembly_version_that_the_title_bar_shows()
    {
        Assembly assembly = typeof(AboutViewModel).Assembly;

        var about = AboutViewModel.FromAssembly(assembly, () => { }, Guide, Copy);

        Assert.StartsWith(Text(Strings.About_Version, AboutViewModel.VersionText(assembly.GetName().Version)!), about.MetaLine, StringComparison.Ordinal);
        Assert.Equal("2.0", AboutViewModel.VersionText(new Version(2, 0, 0, 0)));
        Assert.Equal("2.1.3", AboutViewModel.VersionText(new Version(2, 1, 3, 0)));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-226")]
    public async Task About_is_a_dialog_with_one_default_Close_button_and_its_log_link_opens_the_log_folder()
    {
        using AppWorld world = AppWorld.Create();
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        var platform = new FakePlatform();
        using ShellViewModel shell = ShellRig.Create(new FakeEngine(), ui, TimeProvider.System, "C:/fake/games.json", platform, gate, dialogs, null, world.Log);
        dialogs.WhileOpen = async (request, _) =>
        {
            ((AboutViewModel)request.Content!).OpenLogFolderCommand.Execute(null);
            await shell.OpenTask;
        };

        shell.AboutCommand.Execute(null);
        await shell.FlowTask.WaitAsync(Timeout, Ct);

        DialogRequest request = Assert.Single(dialogs.Requests);
        Assert.Equal(Strings.About_Name, request.Title);
        Assert.IsType<AboutViewModel>(request.Content);
        DialogButton close = Assert.Single(request.Buttons);
        Assert.Equal(Strings.About_Close, close.Text);
        Assert.True(close.IsDefault);
        Assert.True(close.IsDismiss);
        Assert.Equal([world.Log.Folder], platform.OpenedFolders);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-225")]
    public async Task Open_log_folder_creates_the_folder_before_the_first_entry_and_opens_it()
    {
        using AppWorld world = AppWorld.Create();
        world.Log.Level = LogLevel.Error;
        var ui = new ManualDispatcher();
        var platform = new FakePlatform();
        using ShellViewModel shell = ShellRig.Create(new FakeEngine(), ui, TimeProvider.System, "C:/fake/games.json", platform, null, null, null, world.Log);
        Assert.False(Directory.Exists(world.Log.Folder));

        shell.OpenLogFolderCommand.Execute(null);
        await shell.OpenTask.WaitAsync(Timeout, Ct);

        Assert.True(Directory.Exists(world.Log.Folder));
        Assert.Equal([world.Log.Folder], platform.OpenedFolders);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-225")]
    public async Task A_log_folder_that_cannot_be_opened_is_said_in_the_status_text()
    {
        using AppWorld world = AppWorld.Create();
        var ui = new ManualDispatcher();
        var platform = new FakePlatform { FolderResult = new OpenResult(OpenOutcome.NotFound) };
        using ShellViewModel shell = ShellRig.Create(new FakeEngine(), ui, TimeProvider.System, "C:/fake/games.json", platform, null, null, null, world.Log);

        shell.OpenLogFolderCommand.Execute(null);
        await shell.OpenTask.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(Strings.Open_NotFound, shell.StatusText);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-UI-297")]
    public async Task The_guide_link_opens_the_guide_and_says_which_copy_it_was(bool online)
    {
        int asked = 0;
        var about = new AboutViewModel("2.0", null, () => { }, () =>
        {
            asked++;
            return new GuideOpen(OpenOutcome.Opened, online);
        }, Copy);
        Assert.Null(about.Status);

        await about.OpenGuideCommand.ExecuteAsync(null);

        Assert.Equal(1, asked);
        Assert.Equal(online ? Strings.About_GuideOnline : Strings.About_GuideOpened, about.Status);
        Assert.False(about.StatusIsError);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-297")]
    public async Task A_second_press_replaces_the_line_and_a_guide_that_did_not_open_says_why()
    {
        var answers = new Queue<GuideOpen>(
        [
            new GuideOpen(OpenOutcome.Failed, Online: false, "No application is associated."),
            new GuideOpen(OpenOutcome.Opened, Online: true),
        ]);
        var about = new AboutViewModel("2.0", null, () => { }, answers.Dequeue, Copy);
        List<string?> changed = [];
        about.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        await about.OpenGuideCommand.ExecuteAsync(null);

        Assert.Equal(Failed("No application is associated."), about.Status);
        Assert.True(about.StatusIsError);
        Assert.Contains(nameof(AboutViewModel.Status), changed);

        await about.OpenGuideCommand.ExecuteAsync(null);

        Assert.Equal(Strings.About_GuideOnline, about.Status);
        Assert.False(about.StatusIsError);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-297")]
    public async Task The_link_asks_the_platform_and_About_stays_open_with_nothing_said_outside_it()
    {
        using AppWorld world = AppWorld.Create();
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        var platform = new FakePlatform { GuideResult = new GuideOpen(OpenOutcome.Failed, Online: true, "No browser.") };
        using ShellViewModel shell = ShellRig.Create(new FakeEngine(), ui, TimeProvider.System, "C:/fake/games.json", platform, gate, dialogs, null, world.Log);
        string? said = null;
        dialogs.WhileOpen = async (request, _) =>
        {
            var about = (AboutViewModel)request.Content!;
            await about.OpenGuideCommand.ExecuteAsync(null);
            said = about.Status;
        };

        shell.AboutCommand.Execute(null);
        await shell.FlowTask.WaitAsync(Timeout, Ct);
        ui.RunPending();

        Assert.Equal(1, platform.OpenedGuides);
        Assert.Equal(Failed("No browser."), said);
        Assert.Single(dialogs.Requests);
        Assert.Null(shell.StatusText);
    }

    [Theory]
    [InlineData("en-US", "en", "en")]
    [InlineData("de-AT", "de", "de")]
    [InlineData("de-AT", "en", "en")]
    [Trait("Behavior", "BHV-UI-298")]
    public void The_offline_guide_beside_the_app_is_the_file_that_is_started(string language, string shipped, string opened)
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory("sgb-guide-");
        try
        {
            string index = Path.Combine(root.CreateSubdirectory(Path.Combine("help", shipped)).FullName, "index.html");
            File.WriteAllText(index, "<html></html>");
            List<ProcessStartInfo> started = [];
            var platform = new ShellPlatform(info =>
            {
                started.Add(info);
                return new OpenResult(OpenOutcome.Opened);
            });

            GuideOpen result = platform.OpenGuide(root.FullName, language);

            Assert.Equal(new GuideOpen(OpenOutcome.Opened, Online: false), result);
            ProcessStartInfo info = Assert.Single(started);
            Assert.Equal(Path.Combine(root.FullName, "help", opened, "index.html"), info.FileName);
            Assert.True(info.UseShellExecute);
            Assert.Empty(info.Arguments);
            Assert.Empty(info.ArgumentList);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("en-US", "en")]
    [InlineData("de-AT", "de")]
    [InlineData("fr-FR", "en")]
    [Trait("Behavior", "BHV-UI-298")]
    public void Without_an_offline_copy_the_guide_on_the_web_is_started_in_the_language_of_Windows(string language, string site)
    {
        DirectoryInfo root = Directory.CreateTempSubdirectory("sgb-guide-");
        try
        {
            List<ProcessStartInfo> started = [];
            var platform = new ShellPlatform(info =>
            {
                started.Add(info);
                return new OpenResult(OpenOutcome.Failed, "No browser.");
            });

            GuideOpen result = platform.OpenGuide(root.FullName, language);

            // The reason of a start that failed is handed on.
            Assert.Equal(new GuideOpen(OpenOutcome.Failed, Online: true, "No browser."), result);
            ProcessStartInfo info = Assert.Single(started);
            Assert.Equal("https://argusloom.github.io/SavegameBunker/" + site + "/", info.FileName);
            Assert.True(info.UseShellExecute);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("https://argusloom.github.io.example.org/SavegameBunker/en/")]
    [InlineData("https://argusloom.github.io/SavegameBunkerX/")]
    [InlineData("https://argusloom.github.io/SavegameBunker/../other/")]
    [InlineData("https://argusloom.github.io/SavegameBunker/%2e%2e/other/")]
    [InlineData("https://argusloom.github.io/other/?u=https://argusloom.github.io/SavegameBunker/")]
    [InlineData("https://argusloom.github.io@example.org/SavegameBunker/en/")]
    [InlineData("https://user@argusloom.github.io/SavegameBunker/en/")]
    [InlineData("https://argusloom.github.io:8443/SavegameBunker/en/")]
    [InlineData("http://argusloom.github.io/SavegameBunker/en/")]
    [InlineData("https://www.pcgamingwiki.com/")]
    [InlineData("file:///C:/Windows/notepad.exe")]
    [InlineData("C:\\Windows\\notepad.exe")]
    [InlineData("help/en/index.html")]
    [InlineData("")]
    [Trait("Behavior", "BHV-UI-298")]
    public void An_address_outside_the_guide_site_is_not_started(string address)
    {
        List<ProcessStartInfo> started = [];
        var platform = new ShellPlatform(info =>
        {
            started.Add(info);
            return new OpenResult(OpenOutcome.Opened);
        });

        OpenResult result = platform.OpenGuideAddress(address);

        Assert.Equal(OpenOutcome.NotFound, result.Outcome);
        Assert.Empty(started);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [Trait("Behavior", "BHV-UI-298")]
    public void The_address_of_the_guide_is_started(string language)
    {
        List<ProcessStartInfo> started = [];
        var platform = new ShellPlatform(info =>
        {
            started.Add(info);
            return new OpenResult(OpenOutcome.Opened);
        });

        OpenResult result = platform.OpenGuideAddress(HelpPath.OnlineGuideUrl(language));

        Assert.Equal(OpenOutcome.Opened, result.Outcome);
        Assert.Equal(HelpPath.OnlineGuideUrl(language), Assert.Single(started).FileName);
    }

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-297")]
    [Trait("Behavior", "BHV-UI-308")]
    public async Task About_shows_the_guide_link_beside_the_log_link_and_its_line_under_them_in_both_themes(ApplicationTheme theme)
    {
        host.Binding.Clear();
        using AppWorld world = AppWorld.Create();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            var platform = new FakePlatform { GuideResult = new GuideOpen(OpenOutcome.Opened, Online: true) };
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")), platform: platform, log: world.Log);
            rig.Window.Width = rig.Window.MinWidth;
            rig.Window.Height = rig.Window.MinHeight;
            await rig.SettleAsync();
            rig.Shell.AboutCommand.Execute(null);
            ShellDialog dialog = await ShownAsync(rig);
            await rig.SettleAsync();

            Wpf.Ui.Controls.Button Link(string id) =>
                Visuals.All(dialog).OfType<Wpf.Ui.Controls.Button>().Single(button => AutomationProperties.GetAutomationId(button) == id);
            Wpf.Ui.Controls.Button guide = Link("AboutOpenGuide");
            Wpf.Ui.Controls.Button logFolder = Link("AboutOpenLogFolder");
            Assert.Contains(Strings.About_Guide, Visuals.All(guide).OfType<TextBlock>().Select(text => text.Text));
            Point guideAt = guide.TranslatePoint(default, dialog);
            Point logAt = logFolder.TranslatePoint(default, dialog);
            Assert.Equal(guideAt.Y, logAt.Y, 0.5);
            Assert.True(guideAt.X + guide.ActualWidth <= logAt.X, "The guide link is not left of the log folder link.");

            // The links stand under a line; the guide is the one in the accent colour, the other two are quieter.
            Wpf.Ui.Controls.Button copy = Link("AboutCopyVersion");
            Assert.True(Visuals.Get<Border>(dialog, "AboutLine").TranslatePoint(default, dialog).Y < guideAt.Y, "The line is not above the links.");
            Assert.Equal(Brush("SavegameBunkerT2Brush"), ((SolidColorBrush)logFolder.Foreground).Color);
            Assert.Equal(Brush("SavegameBunkerT2Brush"), ((SolidColorBrush)copy.Foreground).Color);

            var line = Visuals.Get<TextBlock>(dialog, "AboutStatus");
            Assert.False(line.IsVisible);
            Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(line));
            int shown = 0;
            System.Windows.Data.Binding.AddTargetUpdatedHandler(line, (_, _) => shown++);
            double width = dialog.ActualWidth;
            double height = dialog.ActualHeight;

            async Task PressAsync()
            {
                guide.Command.Execute(null);
                await rig.UntilAsync(() => ((IAsyncRelayCommand)guide.Command).ExecutionTask is { IsCompleted: true });
                await rig.SettleAsync();
            }

            await PressAsync();

            Assert.True(line.IsVisible);
            Assert.Equal(Strings.About_GuideOnline, line.Text);
            Assert.False(Visuals.HasErrorIconBeside(line), "A guide that opened has an error icon.");
            Assert.Equal(Brush("SavegameBunkerTextBrush"), ((SolidColorBrush)line.Foreground).Color);
            Assert.Equal(Brush("SavegameBunkerAccentBrush"), ((SolidColorBrush)guide.Foreground).Color);
            Assert.True(line.TranslatePoint(default, dialog).Y >= guideAt.Y + guide.ActualHeight, "The line is not under the links.");
            Assert.Equal(width, dialog.ActualWidth);
            Assert.Equal(1, shown);

            // The line has its room from the start, so the dialog does not jump when it appears.
            Assert.Equal(height, dialog.ActualHeight, 0.5);
            copy.Command.Execute(null);
            await rig.SettleAsync();
            Assert.Equal(Strings.About_Copied, line.Text);
            Assert.Equal(height, dialog.ActualHeight, 0.5);
            shown = 1;

            // The same answer again is a new line for a screen reader.
            await PressAsync();
            Assert.Equal(2, shown);

            platform.GuideResult = new GuideOpen(OpenOutcome.Failed, Online: false, "No application is associated with the specified file.");
            await PressAsync();
            Assert.True(Visuals.HasErrorIconBeside(line), "The guide that did not open has no error icon.");

            Assert.Equal(Failed("No application is associated with the specified file."), line.Text);
            Assert.Equal(Brush("SavegameBunkerBadBrush"), ((SolidColorBrush)line.Foreground).Color);
            Assert.Equal(width, dialog.ActualWidth);
            Assert.Equal(3, platform.OpenedGuides);
            Scaling.AssertFits(dialog, rig.Window);
            Assert.Empty(host.Binding.Errors);

            Link("DialogButton:close").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            await rig.SettleAsync();
        }));
    }

    private static Color Brush(string key) => ((SolidColorBrush)Application.Current.FindResource(key)).Color;

    private static ContextMenu Open(ContextMenu menu, FrameworkElement target)
    {
        menu.PlacementTarget = target;
        menu.IsOpen = true;
        return menu;
    }

    private static async Task InThemeAsync(ApplicationTheme theme, Func<Task> work)
    {
        SavegameBunker.App.Infrastructure.ThemeTokens.Attach(Application.Current);
        ApplicationTheme before = ApplicationThemeManager.GetAppTheme();
        ApplicationThemeManager.Apply(theme, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
        try
        {
            await work();
        }
        finally
        {
            ApplicationThemeManager.Apply(before, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-225")]
    public async Task The_Settings_menu_holds_every_entry_of_the_spec_and_every_entry_is_on()
    {
        using AppWorld world = AppWorld.Create();
        Directory.CreateDirectory(Path.GetDirectoryName(world.SettingsFile)!);
        await File.WriteAllTextAsync(world.SettingsFile, """{ "lastCatalog": "C:/lists/retro.json" }""", Ct);
        SettingsKeeper keeper = await SettingsKeeper.LoadAsync(world.Settings, world.Log, TimeSpan.FromSeconds(60), TimeProvider.System, Ct);
        await host.InvokeAsync(async () =>
        {
            var engine = new FakeEngine(("alpha", "Alpha Quest"))
            {
                StatusResult = game => Reports.Of(StatusVerdictKind.UpToDate, newest: TimeProvider.System.GetLocalNow().DateTime, game: game.Value),
            };
            using WindowRig rig = WindowRig.OpenUnstarted(engine, settings: keeper, log: world.Log);
            Task start = rig.Shell.StartAsync();
            await rig.UntilAsync(() => start.IsCompleted);
            await rig.Shell.ReopenTask;
            await engine.Queue.Drained.WaitAsync(Timeout, Ct);
            await rig.SettleAsync();

            Wpf.Ui.Controls.Button settings = Visuals.Get<Wpf.Ui.Controls.Button>(rig.Window, "SettingsButton");
            ContextMenu menu = Open(settings.ContextMenu!, settings);
            string[] expected =
            [
                Strings.Menu_ChangeBackupFolder, Strings.Menu_Refresh, Strings.Menu_OpenGamesList, Strings.Menu_Reopen, Strings.Menu_OpenLogFolder,
                Strings.Menu_ThemeFollow, Strings.Menu_ThemeLight, Strings.Menu_ThemeDark, Strings.Menu_About,
            ];
            MenuItem[] items = [.. menu.Items.OfType<MenuItem>()];
            Assert.Equal(expected, items.Select(item => (string)item.Header));
            // No entry is off: "Theme" over the three theme entries is a caption, and the three show which one is in place.
            Assert.All(items, item => Assert.True(item.IsEnabled));
            Assert.Contains(menu.Items.OfType<TextBlock>(), text => text.Text == Strings.Menu_Theme);
            MenuItem[] themes = [.. items.Where(item => (string)item.Header is var header && (header == Strings.Menu_ThemeFollow || header == Strings.Menu_ThemeLight || header == Strings.Menu_ThemeDark))];
            Assert.All(themes, item => Assert.True(item.IsCheckable));
            Assert.Equal([true, false, false], themes.Select(item => item.IsChecked));
            Assert.Equal("retro.json", items.First(item => (string)item.Header == Strings.Menu_Reopen).InputGestureText);

            // The caption on top names the backup folder the sweep found.
            string backupsGoTo = string.Format(System.Globalization.CultureInfo.CurrentCulture, System.Text.CompositeFormat.Parse(Strings.Menu_BackupsGoTo), rig.Shell.StatusBar.FolderTooltip);
            Assert.Contains(menu.Items.OfType<TextBlock>(), text => text.Text == backupsGoTo);
        });
    }

    private static async Task<ShellDialog> ShownAsync(WindowRig rig)
    {
        await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any());
        return Visuals.All(rig.Window).OfType<ShellDialog>().First();
    }

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-226")]
    public async Task About_shows_the_icon_at_88_the_texts_and_the_link_and_fits_the_smallest_window_in_both_themes(ApplicationTheme theme)
    {
        host.Binding.Clear();
        using AppWorld world = AppWorld.Create();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")), log: world.Log);
            rig.Window.Width = rig.Window.MinWidth;
            rig.Window.Height = rig.Window.MinHeight;
            await rig.SettleAsync();

            rig.Shell.AboutCommand.Execute(null);
            ShellDialog dialog = await ShownAsync(rig);
            await rig.SettleAsync();

            Image icon = Visuals.Get<Image>(dialog, "AboutIcon");
            Assert.Equal(88, icon.ActualWidth);
            Assert.Equal(88, icon.ActualHeight);
            Assert.Equal(BitmapScalingMode.HighQuality, RenderOptions.GetBitmapScalingMode(icon));
            string[] texts = [.. Visuals.All(dialog).OfType<TextBlock>().Select(text => text.Text)];
            Assert.False(Visuals.Get<FrameworkElement>(dialog, "DialogTitle").IsVisible, "The name stands twice: in the title row and in the content.");
            Assert.Contains(Strings.About_Name, texts);
            Assert.Contains(Strings.About_Sentence, texts);
            Assert.Contains(texts, text => text.EndsWith(Strings.About_Copyright, StringComparison.Ordinal));
            Assert.Contains(Strings.About_Copy, texts);
            Assert.Contains(Strings.About_LogFolder, texts);

            // One left edge: the drawn shield (15 DIP of the 88 are clear on its left), the sentence and the symbol of the first link.
            TextBlock sentence = Visuals.All(dialog).OfType<TextBlock>().Single(text => text.Text == Strings.About_Sentence);
            Wpf.Ui.Controls.Button guide = Visuals.All(dialog).OfType<Wpf.Ui.Controls.Button>().Single(button => AutomationProperties.GetAutomationId(button) == "AboutOpenGuide");
            FrameworkElement symbol = Visuals.All(guide).OfType<Wpf.Ui.Controls.SymbolIcon>().First();
            double edge = sentence.TranslatePoint(default, dialog).X;
            Assert.Equal(edge, icon.TranslatePoint(default, dialog).X + 15, 1.0);
            Assert.Equal(edge, symbol.TranslatePoint(default, dialog).X, 1.0);
            Wpf.Ui.Controls.Button close = Visuals.All(dialog).OfType<Wpf.Ui.Controls.Button>().Single(button => AutomationProperties.GetAutomationId(button) == "DialogButton:close");
            Assert.Equal(Wpf.Ui.Controls.ControlAppearance.Primary, close.Appearance);

            Point topLeft = dialog.TranslatePoint(default, rig.Window);
            Assert.True(topLeft.Y >= 0, "The dialog starts above the window.");
            Assert.True(topLeft.Y + dialog.ActualHeight <= rig.Window.ActualHeight, "The dialog runs past the bottom of the window.");
            Assert.True(topLeft.X + dialog.ActualWidth <= rig.Window.ActualWidth, "The dialog runs past the right edge of the window.");
            Assert.Empty(host.Binding.Errors);

            close.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            await rig.SettleAsync();
        }));
    }

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-227")]
    public async Task The_unexpected_error_dialog_fits_the_smallest_window_in_both_themes_with_its_buttons_in_view(ApplicationTheme theme)
    {
        host.Binding.Clear();
        using AppWorld world = AppWorld.Create();
        await host.InvokeAsync(async () => await InThemeAsync(theme, async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(new FakeEngine(("alpha", "Alpha Quest")), log: world.Log);
            rig.Window.Width = rig.Window.MinWidth;
            rig.Window.Height = rig.Window.MinHeight;
            await rig.SettleAsync();

            rig.Shell.ReportUnexpected(new InvalidOperationException("The disk is full."), CrashActivity.Background);
            ShellDialog dialog = await ShownAsync(rig);
            await rig.SettleAsync();

            Wpf.Ui.Controls.Button close = Visuals.All(dialog).OfType<Wpf.Ui.Controls.Button>().Single(button => AutomationProperties.GetAutomationId(button) == "DialogButton:close");
            Wpf.Ui.Controls.Button details = Visuals.All(dialog).OfType<Wpf.Ui.Controls.Button>().Single(button => AutomationProperties.GetAutomationId(button) == "DialogButton:details");
            Assert.Equal(Wpf.Ui.Controls.ControlAppearance.Primary, close.Appearance);
            Point topLeft = dialog.TranslatePoint(default, rig.Window);
            Assert.True(topLeft.Y >= 0, "The dialog starts above the window.");
            Assert.True(topLeft.Y + dialog.ActualHeight <= rig.Window.ActualHeight, "The dialog runs past the bottom of the window.");
            Assert.True(topLeft.X + dialog.ActualWidth <= rig.Window.ActualWidth, "The dialog runs past the right edge of the window.");
            Assert.True(details.TranslatePoint(default, rig.Window).Y + details.ActualHeight <= rig.Window.ActualHeight, "Open log folder runs past the bottom of the window.");
            Assert.Contains(Strings.Crash_Hint, Visuals.All(dialog).OfType<TextBlock>().Select(text => text.Text));
            Assert.Empty(host.Binding.Errors);

            close.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            await rig.SettleAsync();
        }));
    }
}
