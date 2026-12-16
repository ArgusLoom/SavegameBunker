using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>Plans for the journal tests; the paths sit under a per-test root so they are absolute on every host.</summary>
internal static class JournalSamples
{
    public static string NewId() => Guid.NewGuid().ToString("N");

    /// <summary>A plan for <paramref name="target"/> with times that carry sub-second ticks, so a lossy round trip shows.</summary>
    public static RestorePlan Plan(string root, string target, string? id = null, bool withSafetyArchive = true) =>
        RestorePlan.Create(
            id ?? NewId(),
            GameId.Create("some-game")!,
            "Some Game",
            new DateTime(2026, 12, 15, 10, 30, 0, DateTimeKind.Utc).AddTicks(1234567),
            target,
            target,
            Path.Combine(root, "backups", "some-game", "2026-12-15_11-29-59.zip"),
            new DateTime(2026, 12, 15, 11, 29, 59, DateTimeKind.Unspecified).AddTicks(7654321),
            withSafetyArchive ? Path.Combine(root, "backups", "some-game", "2026-12-15_11-30-00-pre-restore.zip") : null,
            Path.Combine(root, "backups"),
            liveExistedBefore: true);
}

/// <summary>
/// RST-06: the restore journal is published whole or not at all, listed through the strict reader and deleted
/// only on request. Every test builds the engine through <see cref="TestEngine"/> with its own LocalDataRoot,
/// because the default one is shared by all Core tests.
/// </summary>
public sealed class JournalStoreTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private string Journals => _temp.Combine("local", "journals");

    private EngineServices Engine() => TestEngine.Create(
        new KnownFolderValues(
            _temp.Combine("docs"),
            _temp.Combine("savedgames"),
            _temp.Combine("appdata"),
            _temp.Combine("localappdata"),
            _temp.Combine("profile")),
        fileOperations: null,
        new FakeTimeProvider(),
        new AppLocations(_temp.Combine("app"), _temp.Combine("local")));

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-050")]
    public async Task A_published_plan_is_one_json_file_under_the_local_data_root_and_reads_back_equal()
    {
        JournalStore store = Engine().Journals;
        RestorePlan plan = JournalSamples.Plan(_temp.Root, _temp.Combine("saves", "game"));

        string path = await store.PublishAsync(plan, TestContext.Current.CancellationToken);

        Assert.Equal(Path.Combine(Journals, plan.RestoreId + ".json"), path);
        Assert.Equal(Journals, store.Folder);
        Assert.Equal([path], Directory.GetFiles(Journals));
        JournalListing listing = await store.ListAsync(TestContext.Current.CancellationToken);
        Assert.True(listing.Readable);
        JournalEntry entry = Assert.Single(listing.Entries);
        Assert.Equal(path, entry.Path);
        Assert.Equal(JournalCondition.Valid, entry.Condition);
        Assert.Equal(plan, entry.Plan);
        Assert.Null(entry.Problem);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-050")]
    public async Task Delete_removes_the_journal_and_deleting_it_again_succeeds()
    {
        JournalStore store = Engine().Journals;
        string path = await store.PublishAsync(JournalSamples.Plan(_temp.Root, _temp.Combine("saves", "game")), TestContext.Current.CancellationToken);

        await store.DeleteAsync(path, TestContext.Current.CancellationToken);
        await store.DeleteAsync(path, TestContext.Current.CancellationToken);

        Assert.False(File.Exists(path));
        JournalListing listing = await store.ListAsync(TestContext.Current.CancellationToken);
        Assert.True(listing.Readable);
        Assert.Empty(listing.Entries);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-050")]
    public async Task A_folder_that_does_not_exist_lists_as_readable_and_empty()
    {
        JournalListing listing = await Engine().Journals.ListAsync(TestContext.Current.CancellationToken);

        Assert.True(listing.Readable);
        Assert.Empty(listing.Entries);
        Assert.False(Directory.Exists(Journals));
    }
}
