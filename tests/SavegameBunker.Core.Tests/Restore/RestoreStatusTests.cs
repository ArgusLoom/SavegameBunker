using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// The status right after a restore (D-04, RST-05, RST-03): the saves equal an older archive, so the row reads "backed up"
/// and names that archive instead of turning amber and inviting a duplicate backup. The bounds of the search are pinned
/// in <see cref="Backup.StatusEngineTests"/>.
/// </summary>
public sealed class RestoreStatusTests : IDisposable
{
    private static readonly GameId Alpha = GameId.Create(RestoreWorld.Game)!;

    private readonly RestoreWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    // The fake clock and the real file times must agree: archives are named from the fake clock (2026-12-11 08:00 and a
    // minute more per backup), so a save written "in the past" of that clock is what a real player's save looks like.
    private void SetTimes(DateTime stamp)
    {
        foreach (string file in Directory.EnumerateFiles(_world.SaveFolder, "*", SearchOption.AllDirectories))
        {
            File.SetLastWriteTimeUtc(file, stamp);
        }
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-143")]
    public async Task After_restoring_an_older_archive_the_status_is_up_to_date_and_names_that_archive()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        EngineServices engine = _world.Backup.Engine();
        _world.Backup.WriteSave("slot.dat", "first");
        SetTimes(new DateTime(2026, 12, 11, 7, 0, 0, DateTimeKind.Utc));
        StoredArchive older = await _world.BackUpAsync(load);
        _world.Backup.WriteSave("slot.dat", "second, longer");
        SetTimes(new DateTime(2026, 12, 11, 7, 30, 0, DateTimeKind.Utc));
        StoredArchive newer = await _world.BackUpAsync(load);
        Assert.Equal(StatusVerdictKind.UpToDate, (await engine.Status.CheckAsync(load, Alpha, null, Ct)).Verdict.Kind);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, older);
        StatusReport report = await engine.Status.CheckAsync(load, Alpha, null, Ct);

        Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Equal("first", await File.ReadAllTextAsync(Path.Combine(_world.SaveFolder, "slot.dat"), Ct));
        Assert.Equal(StatusVerdictKind.UpToDate, report.Verdict.Kind);
        Assert.Equal(older.FullPath, report.Verdict.MatchedArchive!.FullPath);
        Assert.Equal(newer.FullPath, report.Newest!.FullPath);
        Assert.Equal(report.Newest.TakenAt, report.Verdict.NewestTakenAt);
        Assert.False(BackupNeed.Of(report.Verdict.Kind));
    }

    [Fact]
    [Trait("Behavior", "BHV-STATUS-146")]
    public async Task After_restoring_a_legacy_archive_the_status_is_still_changed_because_it_has_no_manifest_to_match()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        EngineServices engine = _world.Backup.Engine();
        _world.Backup.WriteSave("current.dat", "what the game has now");
        SetTimes(new DateTime(2026, 12, 11, 7, 0, 0, DateTimeKind.Utc));
        await _world.BackUpAsync(load);
        Directory.CreateDirectory(_world.ArchiveFolder);
        string path = Path.Combine(_world.ArchiveFolder, "2026-12-08_100341.zip");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "v1", "plain.zip"), path);
        StoredArchive legacy = _world.ArchiveAt(engine, path);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, legacy);
        StatusReport report = await engine.Status.CheckAsync(load, Alpha, null, Ct);

        Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Equal(StatusVerdictKind.Changed, report.Verdict.Kind);
        Assert.Null(report.Verdict.MatchedArchive);
        Assert.True(BackupNeed.Of(report.Verdict.Kind));
    }
}
