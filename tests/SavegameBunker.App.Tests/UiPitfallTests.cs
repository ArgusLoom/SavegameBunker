using System.Reflection;
using SavegameBunker.App.Properties;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Operations;

namespace SavegameBunker.App.Tests;

/// <summary>
/// The checklists of the five UI pitfall pages of the wiki (APP-12) that no other test holds: an exception in any flow leaves no command
/// disabled afterwards, and the strings read from several threads give one text with a singular and a plural wherever English needs one.
/// The pages name the tests that hold each line in their "v2 coverage" section.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class UiPitfallTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private static readonly DateTime Newest = new(2026, 12, 10, 18, 30, 0, DateTimeKind.Unspecified);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // What every command of the window answers right now, in one fixed order, so "afterwards" can be compared with "before".
    private static bool[] Enabled(ShellViewModel shell) =>
    [
        shell.BackUpCommand.CanExecute(null),
        shell.BackUpGamesCommand.CanExecute(null),
        shell.BackUpSelectedCommand.CanExecute(null),
        shell.RestoreCommand.CanExecute(null),
        shell.RestoreSelectedGamesCommand.CanExecute(null),
        shell.RefreshCommand.CanExecute(null),
        shell.ChooseBackupFolderCommand.CanExecute(null),
        shell.CancelCommand.CanExecute(null),
    ];

    [Theory]
    [InlineData("backup")]
    [InlineData("bulk backup")]
    [InlineData("restore")]
    [InlineData("refresh")]
    [Trait("Behavior", "BHV-UI-233")]
    public async Task An_exception_in_any_flow_leaves_no_command_disabled_afterwards(string flow)
    {
        var engine = new FakeEngine(("alpha", "Alpha Quest"), ("beta", "Beta Run"))
        {
            StatusResult = game => Reports.Of(StatusVerdictKind.Changed, newest: Newest, game: game.Value),
            Listing = game => new ArchiveListing(true, [Reports.Archive(game.Value, Newest), Reports.Archive(game.Value, Newest.AddDays(-7))]),
        };
        var ui = new ManualDispatcher();
        var gate = new CommandGate();
        var dialogs = new FakeDialogs(gate);
        using ShellViewModel shell = ShellRig.Create(engine, ui, TimeProvider.System, "C:/fake/games.json", new FakePlatform(), gate, dialogs);
        await shell.LoadAsync(Ct);
        ui.RunPending();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        shell.Rows.SelectedRow = shell.Rows.Rows[0];
        dialogs.Answer = request => request.Buttons.FirstOrDefault(button => button.Id == RestorePromptText.RestoreId)?.Id ?? request.DefaultId ?? request.DismissId;
        bool[] before = Enabled(shell);
        Assert.Contains(true, before);

        // The flow throws inside the engine; every other part of the flow goes on as it would.
        var failure = new InvalidOperationException("the disk went away");
        switch (flow)
        {
            case "backup":
                engine.BackUpThrows = failure;
                shell.BackUpCommand.Execute(null);
                break;
            case "bulk backup":
                engine.BackUpThrows = failure;
                shell.BackUpGamesCommand.Execute(null);
                break;
            case "restore":
                engine.RestoreResult = _ => throw failure;
                shell.RestoreCommand.Execute(null);
                await shell.RestoreListTask.WaitAsync(Timeout, Ct);
                break;
            default:
                engine.LoadThrows = failure;
                shell.RefreshCommand.Execute(null);
                break;
        }

        await SettleAsync(shell, ui, engine);

        // The failure was reported, nothing is running, no row is busy, no dialog is left open, and every command answers as before.
        Assert.Contains(dialogs.Requests, request => request.Title == Strings.Crash_Title);
        Assert.Equal(QueuePhase.Idle, engine.Queue.Current.Phase);
        Assert.False(gate.IsDialogOpen);
        Assert.All(shell.Rows.AllRows, row => Assert.Equal(RowActivity.None, row.Activity));
        Assert.Equal(before, Enabled(shell));
    }

    private static async Task SettleAsync(ShellViewModel shell, ManualDispatcher ui, FakeEngine engine)
    {
        // Refresh runs as RefreshTask, the others as FlowTask: both are awaited, or a refresh still loading is asserted on too early.
        await shell.FlowTask.WaitAsync(Timeout, Ct);
        ui.RunPending();
        await shell.RefreshTask.WaitAsync(Timeout, Ct);
        ui.RunPending();
        await engine.Queue.Drained.WaitAsync(Timeout, Ct);
        ui.RunPending();
        await shell.ReportTask.WaitAsync(Timeout, Ct);
        ui.RunPending();
    }

    private static PropertyInfo[] TextProperties() =>
    [
        .. typeof(Strings)
            .GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Where(property => property.PropertyType == typeof(string) && property.GetIndexParameters().Length == 0),
    ];

    [Fact]
    [Trait("Behavior", "BHV-UI-234")]
    public async Task Every_string_read_from_eight_threads_at_once_gives_the_text_one_read_gives()
    {
        PropertyInfo[] texts = TextProperties();
        Assert.True(texts.Length > 100, "The string table was not found.");
        string[] expected = [.. texts.Select(property => (string?)property.GetValue(null) ?? throw new InvalidOperationException(property.Name + " has no text."))];

        string[][] read = await Task.WhenAll(Enumerable.Range(0, 8).Select(thread => Task.Run(
            () => texts.Select((_, index) => (string?)texts[(index + thread * 37) % texts.Length].GetValue(null) ?? string.Empty).ToArray(),
            Ct)));

        for (int thread = 0; thread < read.Length; thread++)
        {
            for (int index = 0; index < texts.Length; index++)
            {
                Assert.Equal(expected[(index + thread * 37) % texts.Length], read[thread][index]);
            }
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-234")]
    public void Every_counted_sentence_has_a_singular_and_a_plural_that_differ()
    {
        // "Band_Cap_Counts_One" is the singular of a sentence whose plural is the unmarked key, "Band_Cap_Counts".
        Dictionary<string, string> byName = TextProperties().ToDictionary(property => property.Name, property => (string)property.GetValue(null)!, StringComparer.Ordinal);
        string[] singulars = [.. byName.Keys.Where(name => name.EndsWith("_One", StringComparison.Ordinal))];
        Assert.True(singulars.Length >= 20, "The singular sentences were not found.");

        foreach (string one in singulars)
        {
            string stem = one[..^"_One".Length];
            string? many = byName.ContainsKey(stem + "_Many") ? stem + "_Many" : byName.ContainsKey(stem) ? stem : null;
            Assert.True(many is not null, one + " has no plural.");
            Assert.NotEqual(byName[one], byName[many]);
        }

        foreach (string many in byName.Keys.Where(name => name.EndsWith("_Many", StringComparison.Ordinal)))
        {
            Assert.True(byName.ContainsKey(many[..^"_Many".Length] + "_One"), many + " has no singular.");
        }
    }
}
