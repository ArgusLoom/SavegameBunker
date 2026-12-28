using System.Globalization;
using System.IO;
using System.Text;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// APP-13: Remove from list. It asks first with Cancel as the default, writes the games list through the one writer, and leaves the
/// selection where the player expects it.
/// </summary>
public sealed class RemoveGameFlowTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Fmt(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);

    private static GameId Id(string id) => GameId.Create(id)!;

    private static FakeEngine Three() => new(("alpha", "Alpha Quest"), ("beta", "Beta Quest"), ("gamma", "Gamma Quest"));

    private static async Task<ShellViewModel> LoadedAsync(FakeEngine engine, FakeDialogs dialogs)
    {
        ShellViewModel shell = ShellRig.Create(engine, new InlineDispatcher(), TimeProvider.System, "C:/fake/games.json", dialogs: dialogs);
        await shell.LoadAsync(Ct);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        return shell;
    }

    // Removes a game as the menu does: its row is the parameter of the command.
    private static async Task RemoveAsync(ShellViewModel shell, string id)
    {
        RowViewModel row = Assert.IsType<RowViewModel>(shell.Rows.Find(Id(id)));
        Assert.True(shell.RemoveGame.Command.CanExecute(row), "Remove from list is off.");
        shell.RemoveGame.Command.Execute(row);
        await shell.FlowTask.WaitAsync(Timeout, Ct);
    }

    private static string[] Listed(ShellViewModel shell) => [.. shell.Rows.Rows.Select(row => row.Id.Value)];

    private static FakeDialogs Confirming() => new() { Answer = _ => "remove" };

    // ---- the question

    [Fact]
    [Trait("Behavior", "BHV-UI-273")]
    public async Task The_question_names_the_game_and_both_folders_and_Cancel_is_the_default()
    {
        FakeEngine engine = Three();
        var dialogs = new FakeDialogs();
        using ShellViewModel shell = await LoadedAsync(engine, dialogs);

        await RemoveAsync(shell, "beta");

        DialogRequest asked = Assert.Single(dialogs.Requests);
        Assert.Equal(Fmt(Strings.Remove_Title, "Beta Quest"), asked.Title);
        Assert.Equal(DialogSeverity.Info, asked.Severity);
        Assert.Equal([Fmt(Strings.Remove_Body, "C:/fake/saves/beta", Path.Combine("C:/fake/backups", "beta"))], asked.Body);
        Assert.Equal([Strings.Remove_Confirm, Strings.Shell_Cancel], asked.Buttons.Select(button => button.Text));
        Assert.Equal("cancel", asked.DefaultId);
        Assert.Equal("cancel", asked.DismissId);
        Assert.All(asked.Buttons, button => Assert.Equal(DialogButtonRole.Secondary, button.Role));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-273")]
    public async Task Without_a_backup_folder_the_question_names_the_save_folder_only()
    {
        FakeEngine engine = Three();
        engine.BackupRootError = OperationError.Of(ErrorCode.PathEmpty);
        var dialogs = new FakeDialogs();
        using ShellViewModel shell = await LoadedAsync(engine, dialogs);

        await RemoveAsync(shell, "beta");

        Assert.Equal([Fmt(Strings.Remove_BodyNoBackups, "C:/fake/saves/beta")], Assert.Single(dialogs.Requests).Body);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Behavior", "BHV-UI-273")]
    public async Task Enter_and_Cancel_write_nothing(bool enter)
    {
        FakeEngine engine = Three();
        var dialogs = new FakeDialogs { Answer = enter ? null : request => request.DismissId };
        using ShellViewModel shell = await LoadedAsync(engine, dialogs);
        shell.Rows.SelectOnly(Id("beta"));

        await RemoveAsync(shell, "beta");

        Assert.Single(dialogs.Requests);
        Assert.Empty(engine.Saves);
        Assert.Equal(["alpha", "beta", "gamma"], Listed(shell));
        Assert.Equal(Id("beta"), shell.Rows.SelectedGameId);
        Assert.False(shell.Snackbar.IsVisible);
    }

    // ---- the removal and the selection

    [Theory]
    [InlineData("beta", "gamma")]
    [InlineData("gamma", "beta")]
    [Trait("Behavior", "BHV-UI-274")]
    public async Task Removing_the_selected_game_writes_the_list_and_selects_the_next_of_its_group_else_the_previous(string removed, string selected)
    {
        FakeEngine engine = Three();
        using ShellViewModel shell = await LoadedAsync(engine, Confirming());
        shell.Rows.SelectOnly(Id(removed));
        string name = shell.Rows.SelectedRow!.Name;

        await RemoveAsync(shell, removed);

        CatalogEdit edit = Assert.Single(engine.Saves);
        Assert.Equal(new CatalogEdit(CatalogEditKind.RemoveGame, name, 1), edit);
        Assert.DoesNotContain(engine.Catalog.Data.Games, game => game.Id == removed);
        Assert.Equal(2, engine.Catalog.Data.Games.Count);
        Assert.DoesNotContain(removed, Listed(shell));
        Assert.Equal(Id(selected), shell.Rows.SelectedGameId);
        Assert.Equal(Fmt(Strings.Remove_Saved, name), shell.Snackbar.Text);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-274")]
    public async Task A_next_game_that_left_the_group_while_the_question_was_open_is_not_the_one_selected()
    {
        FakeEngine engine = Three();
        FakeDialogs dialogs = Confirming();
        using ShellViewModel shell = await LoadedAsync(engine, dialogs);
        shell.Rows.SelectOnly(Id("beta"));
        StatusReport backedUp = Reports.Of(StatusVerdictKind.UpToDate, newest: new DateTime(2026, 12, 1, 10, 0, 0), game: "gamma");
        dialogs.WhileOpen = (_, _) =>
        {
            // The sweep after the write checks every game again: it has to give gamma the same answer, whenever it runs.
            engine.StatusResult = game => game == Id("gamma") ? backedUp : Reports.Of(StatusVerdictKind.NeverBackedUp, game: game.Value);
            shell.Rows.Complete(Id("gamma"), StatusChecked.Of(backedUp));
            return Task.CompletedTask;
        };

        await RemoveAsync(shell, "beta");
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);

        Assert.Equal(GameGroup.BackedUp, shell.Rows.Find(Id("gamma"))!.Group);
        Assert.Equal(Id("alpha"), shell.Rows.SelectedGameId);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-275")]
    public async Task Removing_a_game_that_is_not_selected_leaves_the_selection_where_it_is()
    {
        FakeEngine engine = Three();
        using ShellViewModel shell = await LoadedAsync(engine, Confirming());
        shell.Rows.SelectOnly(Id("alpha"));

        await RemoveAsync(shell, "beta");

        Assert.Equal(["alpha", "gamma"], Listed(shell));
        Assert.Equal(Id("alpha"), shell.Rows.SelectedGameId);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-275")]
    public async Task Removing_a_ticked_game_keeps_the_other_ticks_and_says_that_the_selection_changed()
    {
        FakeEngine engine = Three();
        using ShellViewModel shell = await LoadedAsync(engine, Confirming());
        shell.Rows.SetSelection([Id("alpha"), Id("beta"), Id("gamma")], Id("gamma"));
        List<string?> raised = [];
        shell.Rows.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        await RemoveAsync(shell, "alpha");

        Assert.Equal([Id("beta"), Id("gamma")], shell.Rows.SelectedIds);
        Assert.Equal(Id("gamma"), shell.Rows.SelectedGameId);
        Assert.Contains(nameof(RowListViewModel.SelectedIds), raised);
    }

    [Theory]
    [InlineData("alpha", "beta")]
    [InlineData("beta", "gamma")]
    [Trait("Behavior", "BHV-UI-275")]
    public async Task A_removal_that_leaves_one_tick_ends_the_multi_select(string removed, string selected)
    {
        FakeEngine engine = Three();
        using ShellViewModel shell = await LoadedAsync(engine, Confirming());
        shell.Rows.SetSelection([Id("alpha"), Id("beta")], Id("beta"));

        await RemoveAsync(shell, removed);

        Assert.False(shell.Rows.IsMultiSelect);
        Assert.All(shell.Rows.Rows, row => Assert.False(row.IsChecked));
        Assert.Equal([Id(selected)], shell.Rows.SelectedIds);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-276")]
    public async Task Removing_the_last_game_leads_to_the_first_run_state()
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"));
        using ShellViewModel shell = await LoadedAsync(engine, Confirming());

        await RemoveAsync(shell, "alpha");

        Assert.True(shell.ShowFirstRun);
        Assert.False(shell.ShowColumns);
        Assert.Null(shell.Rows.SelectedGameId);
        Assert.Null(shell.StatusText);
    }

    // ---- when it is off and when the writer refuses

    [Fact]
    [Trait("Behavior", "BHV-UI-278")]
    public async Task Remove_from_list_is_off_without_a_row_while_something_runs_and_while_a_dialog_is_open()
    {
        FakeEngine engine = Three();
        var gate = new CommandGate();
        ShellViewModel shell = ShellRig.Create(
            engine, new InlineDispatcher(), TimeProvider.System, "C:/fake/games.json", gate: gate, dialogs: new FakeDialogs(gate));
        using ShellViewModel owned = shell;
        await shell.LoadAsync(Ct);
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        RowViewModel row = shell.Rows.Find(Id("beta"))!;
        Assert.True(shell.RemoveGame.Command.CanExecute(row));
        Assert.False(shell.RemoveGame.Command.CanExecute(null));

        gate.SetDialogOpen(true);
        Assert.False(shell.RemoveGame.Command.CanExecute(row));
        gate.SetDialogOpen(false);

        FakeEngine.Gate hold = engine.Hold();
        shell.Rows.SelectOnly(Id("alpha"));
        shell.BackUpCommand.Execute(null);
        await hold.Entered.Task.WaitAsync(Timeout, Ct);
        Assert.False(shell.RemoveGame.Command.CanExecute(row));
        hold.Release();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-278")]
    public async Task A_list_that_was_changed_outside_is_not_overwritten_and_the_dialog_asks_to_remove_again()
    {
        FakeEngine engine = Three();
        engine.SaveResult = (_, edit) => CatalogSaveResult.Refused(OperationError.Of(ErrorCode.CatalogChangedExternally, "games.json"), edit);
        var dialogs = new FakeDialogs { Answer = request => request.Buttons.Any(button => button.Id == "remove") ? "remove" : "close" };
        using ShellViewModel shell = await LoadedAsync(engine, dialogs);

        await RemoveAsync(shell, "beta");

        Assert.Equal(2, dialogs.Requests.Count);
        Assert.EndsWith(Fmt(Strings.Edit_Again_RemoveGame, "Beta Quest"), dialogs.Requests[1].Body[^1], StringComparison.Ordinal);
        Assert.Equal(["alpha", "beta", "gamma"], Listed(shell));
        Assert.False(shell.Snackbar.IsVisible);
    }

    private sealed class InlineDispatcher : IUiDispatcher
    {
        public void Post(Action action) => action();
    }
}
