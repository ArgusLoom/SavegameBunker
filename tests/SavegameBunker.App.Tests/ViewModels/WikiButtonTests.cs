using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.App.Views;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.KnownGames;
using Wpf.Ui.Appearance;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-13, T-08-06: the PCGamingWiki lookup of Add a game and of Change save folder. No test opens a browser: the flows run over
/// <see cref="FakePlatform"/>, and the real <see cref="ShellPlatform"/> is only asked for addresses it has to refuse.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class WikiButtonTests(StaHost host)
{
    private const string Witcher3 = "the-witcher-3-wild-hunt";

    private const string Gwent = "gwent-the-witcher-card-game";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    // The Witcher 3 has a folder on this PC; no folder can be worked out for Gwent.
    private static FakeEngine Engine() => new(("alpha-quest", "Alpha Quest"))
    {
        KnownPlaces = [new(KnownGamesCatalog.All.Single(game => game.Id == Witcher3), "D:/KG/Witcher3", true)],
    };

    // Opens Add a game, lets the test look, and cancels.
    private static async Task AskAsync(FakeEngine engine, FakePlatform platform, Func<AddGameViewModel, Task> look)
    {
        var dialogs = new FakeDialogs();
        using ShellViewModel shell = ShellRig.Create(engine, new Inline(), TimeProvider.System, "C:/fake/games.json", platform, dialogs: dialogs);
        dialogs.WhileOpen = (request, _) => request.Content is AddGameViewModel content ? look(content) : Task.CompletedTask;
        dialogs.Answer = request => request.DismissId;
        await shell.AddGame.RunAsync(engine.Catalog, null, Ct).WaitAsync(Timeout, Ct);
        Assert.Single(dialogs.Requests);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-265")]
    public async Task The_lookup_is_off_while_the_name_is_blank()
    {
        var platform = new FakePlatform();

        await AskAsync(Engine(), platform, content =>
        {
            Assert.False(content.WikiCommand.CanExecute(null));
            content.Name = "   ";
            Assert.False(content.WikiCommand.CanExecute(null));
            content.Name = "x";
            Assert.True(content.WikiCommand.CanExecute(null));
            return Task.CompletedTask;
        });

        Assert.Empty(platform.OpenedUrls);
    }

    [Theory]
    [InlineData("The Witcher 3: Wild Hunt")]
    [InlineData("tw3")]
    [Trait("Behavior", "BHV-UI-265")]
    public async Task An_exact_name_fills_the_form_over_a_typed_folder_and_opens_nothing(string name)
    {
        var platform = new FakePlatform();

        await AskAsync(Engine(), platform, async content =>
        {
            await content.Probing;
            content.Choice.Folder = "D:/Mine";
            content.Name = name;
            Assert.Equal("D:/Mine", content.Choice.Folder);

            content.WikiCommand.Execute(null);
            await content.Choice.Settled;

            Assert.Equal("D:/KG/Witcher3", content.Choice.Folder);
            Assert.Equal("The Witcher 3: Wild Hunt", content.Name);
            Assert.Equal(Witcher3, content.Id);
            Assert.False(content.IsSuggestionListOpen);
            Assert.Null(content.WikiMessage);
            Assert.True(content.AddState.IsEnabled);
        });

        Assert.Empty(platform.OpenedUrls);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-265")]
    public async Task An_exact_name_without_a_folder_on_this_PC_keeps_the_typed_folder()
    {
        var platform = new FakePlatform();

        await AskAsync(Engine(), platform, async content =>
        {
            await content.Probing;
            content.Choice.Folder = "D:/Mine";
            content.Name = "Gwent: The Witcher Card Game";

            content.WikiCommand.Execute(null);

            Assert.Equal("D:/Mine", content.Choice.Folder);
            Assert.Equal(Gwent, content.Id);
        });

        Assert.Empty(platform.OpenedUrls);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-265")]
    public async Task An_exact_name_pressed_before_this_PC_answered_replaces_the_typed_folder_afterwards()
    {
        FakeEngine engine = Engine();
        engine.KnownPlacesHeld = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await AskAsync(engine, new FakePlatform(), async content =>
        {
            content.Choice.Folder = "D:/Mine";
            content.Name = "tw3";
            content.WikiCommand.Execute(null);
            Assert.Equal("D:/Mine", content.Choice.Folder);

            engine.KnownPlacesHeld.SetResult();
            await content.Probing;

            Assert.Equal("D:/KG/Witcher3", content.Choice.Folder);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-265")]
    public async Task Any_other_name_opens_the_search_for_the_trimmed_name_once_and_says_nothing()
    {
        var platform = new FakePlatform();

        await AskAsync(Engine(), platform, content =>
        {
            content.Name = "  Zzyzx Test & co  ";

            content.WikiCommand.Execute(null);

            Assert.Null(content.WikiMessage);
            Assert.Equal(string.Empty, content.Choice.Folder);
            return Task.CompletedTask;
        });

        Assert.Equal([WikiUrl.ForGame("Zzyzx Test & co")], platform.OpenedUrls);
        Assert.Equal("https://www.pcgamingwiki.com/w/index.php?search=Zzyzx%20Test%20%26%20co", platform.OpenedUrls[0]);
    }

    [Theory]
    [InlineData("https://www.pcgamingwiki.com.evil.example/")]
    [InlineData("http://www.pcgamingwiki.com/")]
    [InlineData("file:///C:/")]
    [Trait("Behavior", "BHV-UI-266")]
    public void The_platform_refuses_an_address_outside_PCGamingWiki(string address) =>
        Assert.Equal(new OpenResult(OpenOutcome.NotFound), new ShellPlatform().OpenHttps(address));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-UI-266")]
    [Trait("Behavior", "BHV-UI-308")]
    public async Task A_lookup_that_did_not_open_says_so_in_the_dialog_and_not_in_the_snackbar(bool refused)
    {
        var platform = new FakePlatform
        {
            UrlResult = refused ? new OpenResult(OpenOutcome.NotFound) : new OpenResult(OpenOutcome.Failed, "no browser here"),
        };
        string expected = refused ? Strings.Wiki_Refused : Fmt(Strings.Wiki_Failed, "no browser here");
        host.Binding.Clear();

        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Engine(), platform: platform);
            rig.Shell.AddGame.Command.Execute(null);
            ShellDialog dialog = await DialogAsync(rig);
            Button link = Visuals.Get<Button>(dialog, "WikiLink");
            TextBlock status = Visuals.Get<TextBlock>(dialog, "WikiStatus");
            Assert.False(link.IsEnabled);
            Assert.False(status.IsVisible);
            Assert.Equal(Strings.Wiki_Tooltip, link.ToolTip);
            Assert.True(ToolTipService.GetShowOnDisabled(link));
            Assert.Contains(Strings.AddGame_WikiLink, Visuals.All(link).OfType<TextBlock>().Select(block => block.Text));

            Visuals.Get<TextBox>(dialog, "AddGameName").Text = "Zzyzx Test";
            await rig.SettleAsync();
            Assert.True(link.IsEnabled);
            await PressAsync(rig, link);

            Assert.True(status.IsVisible);
            Assert.Equal(expected, status.Text);
            Assert.Same(Application.Current.FindResource("SavegameBunkerBadBrush"), status.Foreground);
            Assert.True(Visuals.HasErrorIconBeside(status), "The failed lookup has no error icon.");
            Assert.True(string.IsNullOrEmpty(rig.Shell.Snackbar.Text));
            Assert.False(rig.Shell.FlowTask.IsCompleted, "The link closed the dialog.");

            // The line belongs to the name that was looked up.
            Visuals.Get<TextBox>(dialog, "AddGameName").Text = "Zzyzx Tes";
            await rig.SettleAsync();
            Assert.False(status.IsVisible);
            Assert.Empty(host.Binding.Errors);
            await CancelAsync(rig, dialog);
        });
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-267")]
    public async Task The_link_of_Change_save_folder_is_in_the_dialog_and_says_a_failure_there()
    {
        var platform = new FakePlatform { UrlResult = new OpenResult(OpenOutcome.Failed, "no browser here") };
        host.Binding.Clear();

        await host.InvokeAsync(async () =>
        {
            using WindowRig rig = await WindowRig.OpenAsync(Engine(), platform: platform);
            rig.Shell.ChangeSaveFolderCommand.Execute(rig.Shell.Rows.Find(GameId.Create("alpha-quest")!));
            ShellDialog dialog = await DialogAsync(rig);
            Button link = Visuals.Get<Button>(dialog, "WikiLink");
            Assert.True(link.IsEnabled);
            Assert.Contains(Strings.AddGame_WikiLink, Visuals.All(link).OfType<TextBlock>().Select(block => block.Text));

            await PressAsync(rig, link);

            TextBlock status = Visuals.Get<TextBlock>(dialog, "WikiStatus");
            Assert.True(status.IsVisible);
            Assert.Equal(Fmt(Strings.Wiki_Failed, "no browser here"), status.Text);
            Assert.Equal([WikiUrl.ForGame("Alpha Quest")], platform.OpenedUrls);
            Assert.Empty(host.Binding.Errors);
            await CancelAsync(rig, dialog);
        });
    }

    [Theory]
    [InlineData(ApplicationTheme.Light)]
    [InlineData(ApplicationTheme.Dark)]
    [Trait("Behavior", "BHV-UI-265")]
    public async Task A_link_that_is_off_has_no_box_behind_it(ApplicationTheme theme)
    {
        await host.InvokeAsync(async () =>
        {
            ThemeTokens.Attach(Application.Current);
            ApplicationTheme before = ApplicationThemeManager.GetAppTheme();
            ApplicationThemeManager.Apply(theme, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
            try
            {
                using WindowRig rig = await WindowRig.OpenAsync(Engine());
                rig.Shell.AddGame.Command.Execute(null);
                ShellDialog dialog = await DialogAsync(rig);
                Button link = Visuals.Get<Button>(dialog, "WikiLink");
                Assert.False(link.IsEnabled);

                Border box = Visuals.All(link).OfType<Border>().First();
                Assert.Equal(0, Assert.IsType<SolidColorBrush>(box.Background).Color.A);
                await CancelAsync(rig, dialog);
            }
            finally
            {
                ApplicationThemeManager.Apply(before, Wpf.Ui.Controls.WindowBackdropType.None, updateAccent: false);
            }
        });
    }

    private static async Task<ShellDialog> DialogAsync(WindowRig rig)
    {
        await rig.UntilAsync(() => Visuals.All(rig.Window).OfType<ShellDialog>().Any());
        return Visuals.All(rig.Window).OfType<ShellDialog>().Single();
    }

    private static async Task PressAsync(WindowRig rig, Button button)
    {
        ((IInvokeProvider)new ButtonAutomationPeer(button).GetPattern(PatternInterface.Invoke)).Invoke();
        await rig.SettleAsync();
    }

    private static async Task CancelAsync(WindowRig rig, ShellDialog dialog)
    {
        Button cancel = Visuals.All(dialog).OfType<Button>().Single(button => button.DataContext is DialogButton { IsDismiss: true });
        await PressAsync(rig, cancel);
        await rig.UntilAsync(() => rig.Shell.FlowTask.IsCompleted);
    }

    private sealed class Inline : IUiDispatcher
    {
        public void Post(Action action) => action();
    }
}
