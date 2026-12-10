using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Tests.Faults;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Operations;

/// <summary>
/// The tracer of plan 02-12: an operation runs on the engine that <see cref="EngineServices.Create"/>
/// builds, the same way App and the acceptance driver build it (CONT-11).
/// </summary>
public sealed class EngineServicesTests
{
    private static KnownFolderValues Folders(string root) => new(
        Documents: Path.Combine(root, "Documents"),
        SavedGames: Path.Combine(root, "Saved Games"),
        AppData: Path.Combine(root, "AppData", "Roaming"),
        LocalAppData: Path.Combine(root, "AppData", "Local"),
        UserProfile: root);

    [Fact]
    public async Task A_backup_kind_operation_runs_through_the_queue_on_the_engine_create_builds()
    {
        using var temp = new TempFolder();
        var clock = new FakeTimeProvider();
        var files = new FaultInjectingFileOperations(new PhysicalFileOperations(clock), FaultPlan.None);
        EngineServices engine = EngineServices.Create(
            Folders(temp.Root),
            new AppLocations(temp.Combine("app"), temp.Combine("data")),
            files,
            new PortablePathCanonicalizer(),
            clock);
        var observer = new RecordingObserver();
        engine.Queue.AttachObserver(observer);
        string folder = temp.Combine("data", "journals");

        StartResult started = engine.Queue.TryStart(new OperationRequest(
            OperationKind.Backup,
            (_, ct) => engine.FileOperations.CreateDirectoryAsync(folder, ct)));
        await engine.Queue.Drained;

        Assert.True(started.IsStarted);
        Assert.True(Directory.Exists(folder));
        Assert.Single(files.CallLog);
        Assert.Empty(observer.Violations);
        Assert.Collection(
            observer.States,
            running =>
            {
                Assert.Equal(1, running.Version);
                Assert.Equal(QueuePhase.Running, running.Phase);
                Assert.Equal(OperationKind.Backup, running.Kind);
                Assert.Equal(started.Id, running.Id);
                Assert.Equal(clock.GetUtcNow(), running.StartedAtUtc);
            },
            idle =>
            {
                Assert.Equal(2, idle.Version);
                Assert.Equal(QueuePhase.Idle, idle.Phase);
                Assert.Null(idle.Id);
            });
        Assert.Equal(observer.States[1], engine.Queue.Current);
    }

    [Fact]
    public void Create_keeps_the_hosts_locations_and_seams()
    {
        var clock = new FakeTimeProvider();
        var files = new PhysicalFileOperations(clock);
        var canonicalizer = new PortablePathCanonicalizer();
        var locations = new AppLocations("exe", "data");

        EngineServices engine = EngineServices.Create(Folders(Path.GetTempPath()), locations, files, canonicalizer, clock);

        Assert.Same(files, engine.FileOperations);
        Assert.Same(canonicalizer, engine.Canonicalizer);
        Assert.Same(clock, engine.Clock);
        Assert.Same(locations, engine.Locations);
    }

    [Fact]
    public void Create_rejects_a_missing_argument()
    {
        var clock = new FakeTimeProvider();
        var files = new PhysicalFileOperations(clock);
        var canonicalizer = new PortablePathCanonicalizer();
        var locations = new AppLocations("exe", "data");
        KnownFolderValues folders = Folders(Path.GetTempPath());

        Assert.Throws<ArgumentNullException>(() => EngineServices.Create(null!, locations, files, canonicalizer, clock));
        Assert.Throws<ArgumentNullException>(() => EngineServices.Create(folders, null!, files, canonicalizer, clock));
        Assert.Throws<ArgumentNullException>(() => EngineServices.Create(folders, locations, null!, canonicalizer, clock));
        Assert.Throws<ArgumentNullException>(() => EngineServices.Create(folders, locations, files, null!, clock));
        Assert.Throws<ArgumentNullException>(() => EngineServices.Create(folders, locations, files, canonicalizer, null!));
    }
}
