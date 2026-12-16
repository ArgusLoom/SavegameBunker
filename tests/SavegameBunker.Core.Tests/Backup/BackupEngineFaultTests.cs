using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// A backup under a fault at every counted file call (CONT-08): a crash, an I/O error or a cancel at any call
/// leaves no archive that does not verify, changes no earlier archive, and the next run removes whatever a
/// dead process left behind (BAK-03, BHV-BACKUP-018).
/// </summary>
public sealed class BackupEngineFaultTests : IDisposable
{
    private const string EarlierName = "2026-12-11_080000.zip";

    // The shape the engine names its staging files in ("." + 32 hex + ".zip.tmp"): the sweep removes only that.
    private const string StaleStagingName = ".00000000000000000000000000000001.zip.tmp";

    private readonly BackupWorld _world = new();
    private readonly PhysicalFileOperations _real;
    private byte[] _earlierBytes = [];

    public BackupEngineFaultTests() => _real = new PhysicalFileOperations(_world.Clock);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string EarlierPath => Path.Combine(_world.ArchiveFolder(), EarlierName);

    public void Dispose() => _world.Dispose();

    /// <summary>
    /// Puts the disk back to one earlier archive and one stale staging file, with a save folder to protect.
    /// Synchronous because the harness asks for a fault plan synchronously.
    /// </summary>
    private void Reset()
    {
        if (Directory.Exists(_world.BackupFolder))
        {
            Directory.Delete(_world.BackupFolder, recursive: true);
        }

        Directory.CreateDirectory(_world.ArchiveFolder());
        File.WriteAllBytes(EarlierPath, _earlierBytes);
        File.WriteAllText(Path.Combine(_world.ArchiveFolder(), StaleStagingName), "leftover from a killed run");
    }

    /// <summary>Takes the earlier archive with a clean engine, then moves the clock on so the run under test names a later one.</summary>
    private async Task<CatalogLoad> PrepareAsync()
    {
        _world.WriteSave("slot.dat", "first");
        _world.WriteSave("nested/deep.dat", "deep");
        CatalogLoad load = await _world.LoadAsync();
        if (Directory.Exists(_world.BackupFolder))
        {
            Directory.Delete(_world.BackupFolder, recursive: true);
        }

        EnsureBackupCreated earlier = Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(_world.Engine(), load, ct: Ct));
        Assert.Equal(EarlierName, earlier.Archive.Name.FileName);
        _earlierBytes = await File.ReadAllBytesAsync(earlier.Archive.FullPath, Ct);
        _world.WriteSave("slot.dat", "second");
        _world.Clock.Advance(TimeSpan.FromMinutes(1));
        return load;
    }

    /// <summary>The counted calls of an unfaulted run and its result, so the harness total can be checked against them.</summary>
    private async Task<int> DryRunAsync(CatalogLoad load)
    {
        Reset();
        FaultInjectingFileOperations wrapper = new(_real, FaultPlan.None);
        EnsureBackupCreated created = Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(_world.Engine(wrapper), load, ct: Ct));
        Assert.Equal("2026-12-11_080100.zip", created.Archive.Name.FileName);
        Assert.Equal(["DeleteFileAsync", "CreateDirectoryAsync", "CreateArchiveAsync", "PublishNewAsync"], wrapper.CallLog.Select(call => call.Member));
        return wrapper.MutatingCalls;
    }

    /// <summary>The oracle every fault shares: nothing unverified is published, the earlier archive is as it was.</summary>
    private async Task AssertSafeAsync(int n)
    {
        Assert.Equal(_earlierBytes, await File.ReadAllBytesAsync(EarlierPath, Ct));
        ArchiveVerifier verifier = new(_real, _world.Clock);
        foreach (string archive in Directory.GetFiles(_world.ArchiveFolder(), "*.zip"))
        {
            Assert.True(
                (await verifier.VerifyAsync(archive, null, Ct)).IsSuccess,
                $"after a fault at call {n} the archive '{Path.GetFileName(archive)}' does not verify");
        }
    }

    /// <summary>The next, clean run succeeds and leaves no staging file, whatever the fault left.</summary>
    private async Task AssertNextRunCleansUpAsync(int n, CatalogLoad load)
    {
        EnsureBackupCreated next = Assert.IsType<EnsureBackupCreated>(await BackupWorld.BackupAsync(_world.Engine(), load, ct: Ct));
        Assert.Empty(Directory.GetFiles(_world.ArchiveFolder(), "*.zip.tmp"));
        Assert.True(File.Exists(next.Archive.FullPath), $"the run after a fault at call {n} published nothing");
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-294")]
    public async Task A_crash_after_any_counted_call_leaves_no_unverified_archive_and_the_next_run_cleans_up()
    {
        CatalogLoad load = await PrepareAsync();
        int expected = await DryRunAsync(load);

        int total = await FaultHarness.ForEachCallIndexAsync(
            planFor: n =>
            {
                Reset();
                return FaultPlan.CrashAfter(n);
            },
            runOnce: async wrapper => await BackupWorld.BackupAsync(_world.Engine(wrapper), load, ct: Ct),
            assertAfter: async (n, wrapper) =>
            {
                await AssertSafeAsync(n);
                await AssertNextRunCleansUpAsync(n, load);
            },
            _real,
            maxCalls: 200);

        Assert.Equal(expected, total);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-294")]
    public async Task An_io_error_at_any_counted_call_fails_or_completes_without_publishing_anything_unverified()
    {
        CatalogLoad load = await PrepareAsync();
        int expected = await DryRunAsync(load);
        EnsureBackupResult? result = null;

        int total = await FaultHarness.ForEachCallIndexAsync(
            planFor: n =>
            {
                Reset();
                result = null;
                return FaultPlan.FailBefore(n);
            },
            runOnce: async wrapper => result = await BackupWorld.BackupAsync(_world.Engine(wrapper), load, ct: Ct),
            assertAfter: async (n, wrapper) =>
            {
                await AssertSafeAsync(n);
                int archives = Directory.GetFiles(_world.ArchiveFolder(), "*.zip").Length;
                if (!wrapper.Triggered)
                {
                    Assert.IsType<EnsureBackupCreated>(result);
                }
                else if (result is EnsureBackupFailed failed)
                {
                    // The failed call decides the code; nothing new may exist, and no staging file of this run remains.
                    Assert.Equal(1, archives);
                    Assert.Equal(
                        wrapper.CallLog.Single(call => call.Index == n).Member switch
                        {
                            "CreateDirectoryAsync" => ErrorCode.BackupRootUnavailable,
                            _ => ErrorCode.WriteFailed,
                        },
                        failed.Error.Code);
                    Assert.DoesNotContain(
                        Directory.GetFiles(_world.ArchiveFolder(), "*.zip.tmp"),
                        path => Path.GetFileName(path) != StaleStagingName);
                }
                else
                {
                    // A stale file that could not be swept is skipped and the backup goes on.
                    Assert.IsType<EnsureBackupCreated>(result);
                    Assert.Equal("DeleteFileAsync", wrapper.CallLog.Single(call => call.Index == n).Member);
                }

                await AssertNextRunCleansUpAsync(n, load);
            },
            _real,
            maxCalls: 200);

        Assert.Equal(expected, total);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-294")]
    public async Task A_cancel_after_any_counted_call_returns_cancelled_with_nothing_new_or_a_complete_verified_archive()
    {
        CatalogLoad load = await PrepareAsync();
        int expected = await DryRunAsync(load);
        EnsureBackupResult? result = null;
        CancellationTokenSource cancel = new();

        int total = await FaultHarness.ForEachCallIndexAsync(
            planFor: n =>
            {
                Reset();
                result = null;
                cancel.Dispose();
                cancel = new CancellationTokenSource();
                return FaultPlan.CancelAfter(n, cancel);
            },
            runOnce: async wrapper => result = await BackupWorld.BackupAsync(_world.Engine(wrapper), load, ct: cancel.Token),
            assertAfter: async (n, wrapper) =>
            {
                await AssertSafeAsync(n);
                Assert.Empty(Directory.GetFiles(_world.ArchiveFolder(), "*.zip.tmp"));
                if (result is EnsureBackupCancelled)
                {
                    Assert.Equal([EarlierPath], Directory.GetFiles(_world.ArchiveFolder(), "*.zip"));
                }
                else
                {
                    // A cancel that arrives after the last call cannot undo a published archive, and it is a whole one.
                    Assert.IsType<EnsureBackupCreated>(result);
                    Assert.Equal(2, Directory.GetFiles(_world.ArchiveFolder(), "*.zip").Length);
                }
            },
            _real,
            maxCalls: 200);

        cancel.Dispose();
        Assert.Equal(expected, total);
    }
}
