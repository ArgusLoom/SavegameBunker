using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using Wpf.Ui.Controls;

namespace SavegameBunker.App.Tests.ViewModels;

/// <summary>
/// The tick state of a multi-selection is the view model's, kept by game id (UI pitfall "read-only grid bindings", APP-12): a tick does
/// not sit in a container the list can recycle or drop, so a search, a clear, a check result and a reload cannot lose it. The list is a
/// ListView with no edit mode, so the v1 trap (a check box in a read-only grid cell that never writes back) cannot occur (PA-20).
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class MultiSelectStateTests(StaHost host)
{
    private static readonly DateTime LastWeek = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Unspecified);

    private static GameId Id(string value) => GameId.Create(value)!;

    private static (GameId Id, string Name, DateTime? NewestBackupAt)[] Games(params (string Id, string Name)[] games) =>
        [.. games.Select(game => (Id(game.Id), game.Name, (DateTime?)null))];

    private static RowListViewModel Loaded(params (string Id, string Name)[] games)
    {
        var list = new RowListViewModel(TimeProvider.System);
        list.SetRoot(BackupRootPresence.Available);
        list.Load(Games(games));
        return list;
    }

    private static string[] Ticked(RowListViewModel list) => [.. list.AllRows.Where(row => row.IsChecked).Select(row => row.Id.Value).Order(StringComparer.Ordinal)];

    [Fact]
    [Trait("Behavior", "BHV-UI-232")]
    public void Ticks_survive_a_search_a_clear_the_results_of_a_check_and_a_reload()
    {
        (string, string)[] games = [("one", "Iron Meridian"), ("two", "Starfall Drift"), ("three", "Lantern Road"), ("four", "Moss Harbour")];
        RowListViewModel list = Loaded(games);
        list.SetSelection([Id("one"), Id("two"), Id("three")], Id("one"));
        Assert.Equal(["one", "three", "two"], Ticked(list));

        // A search that hides two of them, then the clear.
        list.SearchText = "iron";
        Assert.Equal(["one", "three", "two"], Ticked(list));
        Assert.Equal(3, list.SelectedIds.Count);
        list.SearchText = string.Empty;
        Assert.Equal(["one", "three", "two"], Ticked(list));

        // The check arrives for every game; the rows move between groups and keep their tick.
        foreach (string id in new[] { "one", "two", "three", "four" })
        {
            list.Complete(Id(id), Reports.Checked(Reports.Of(id == "four" ? StatusVerdictKind.UpToDate : StatusVerdictKind.Changed, newest: LastWeek, game: id)));
        }

        Assert.Equal(["one", "three", "two"], Ticked(list));
        Assert.Equal(["one", "three", "two"], list.SelectedIds.Select(id => id.Value).Order(StringComparer.Ordinal));

        // A reload of the same list, and one that drops a game and adds another: the rows that stay keep their tick, a new one has none.
        list.Load(Games(games));
        Assert.Equal(["one", "three", "two"], Ticked(list));
        list.Load(Games(("one", "Iron Meridian"), ("three", "Lantern Road"), ("four", "Moss Harbour"), ("five", "Ash Valley")));
        Assert.Equal(["one", "three"], Ticked(list));
        Assert.True(list.IsMultiSelect);

        // A plain click ends it, hidden rows included.
        list.SearchText = "moss";
        list.SelectOnly(Id("four"));
        Assert.Empty(Ticked(list));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-232")]
    public async Task The_ticks_the_window_shows_are_the_ticks_of_the_view_model_after_a_search_and_a_clear()
    {
        await host.InvokeAsync(async () =>
        {
            var engine = new FakeEngine(("one", "Iron Meridian"), ("two", "Starfall Drift"), ("three", "Lantern Road"));
            using WindowRig rig = await WindowRig.OpenAsync(engine);
            System.Windows.Controls.ListView list = Visuals.Get<System.Windows.Controls.ListView>(rig.Window, "GameList");

            int Shown() => Visuals.All(list).OfType<SymbolIcon>().Count(icon => icon.Symbol == SymbolRegular.Checkmark24 && icon.IsVisible);

            rig.Shell.Rows.SetSelection([Id("one"), Id("two")], Id("one"));
            await rig.SettleAsync();
            Assert.Equal(2, Shown());

            rig.Shell.Rows.SearchText = "lantern";
            await rig.UntilAsync(() => list.Items.Count == 1);
            Assert.Equal(0, Shown());
            Assert.Equal(2, rig.Shell.Rows.SelectedIds.Count);

            rig.Shell.Rows.SearchText = string.Empty;
            await rig.UntilAsync(() => list.Items.Count == 3);
            Assert.Equal(2, Shown());
        });
    }
}
