using System.IO.Compression;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Faults;

/// <summary>
/// CONT-08: the fault wrapper and its harness, proven on a trivial three-call operation through the
/// real implementation before any engine code depends on them. A crash at call N must leave exactly
/// the disk of a process killed after that call, and the operation's own rollback must not be able to
/// change it.
/// </summary>
public sealed class FaultInjectionTests
{
    private static readonly byte[] Content = [1, 2, 3];

    private static readonly string[] PlannedNames = ["d.txt", "a.txt", "c.txt", "b.txt"];

    private static PhysicalFileOperations Real() => new(TimeProvider.System);

    /// <summary>
    /// Create a folder, write a staging file, publish it under its final name; on any failure try to
    /// remove the staging file, the way a service rolls back. Three counted calls on success.
    /// </summary>
    private static async Task RunTrivialAsync(FaultInjectingFileOperations ops, string root)
    {
        string folder = Path.Combine(root, "out");
        string staging = Path.Combine(folder, "staging");
        string final = Path.Combine(folder, "final");
        try
        {
            await ops.CreateDirectoryAsync(folder, CancellationToken.None);
            await ops.WriteNewAsync(staging, Content, CancellationToken.None);
            await ops.PublishNewAsync(staging, final, CancellationToken.None);
        }
        catch (Exception)
        {
            await ops.DeleteFileAsync(staging, CancellationToken.None);
            throw;
        }
    }

    private static string Staging(TempFolder temp) => temp.Combine("out", "staging");

    private static string Final(TempFolder temp) => temp.Combine("out", "final");

    [Theory]
    [InlineData(1, true, false, false)]
    [InlineData(2, true, true, false)]
    [InlineData(3, true, false, true)]
    public async Task CrashAfter_n_leaves_the_disk_of_a_process_killed_after_call_n(int n, bool folder, bool staging, bool final)
    {
        using TempFolder temp = new();
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.CrashAfter(n));

        await Assert.ThrowsAsync<SimulatedCrashException>(() => RunTrivialAsync(ops, temp.Root));

        Assert.True(ops.Triggered);
        Assert.Equal(folder, Directory.Exists(temp.Combine("out")));
        Assert.Equal(staging, File.Exists(Staging(temp)));
        Assert.Equal(final, File.Exists(Final(temp)));
    }

    [Fact]
    public async Task The_dead_state_stops_the_rollback_so_the_staging_file_survives_a_crash_after_call_2()
    {
        using TempFolder temp = new();
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.CrashAfter(2));

        await Assert.ThrowsAsync<SimulatedCrashException>(() => RunTrivialAsync(ops, temp.Root));

        // The rollback's DeleteFile met the dead wrapper: it neither reached the disk nor took an index.
        Assert.True(File.Exists(Staging(temp)));
        Assert.Equal(["CreateDirectoryAsync", "WriteNewAsync"], ops.CallLog.Select(entry => entry.Member));
    }

    [Fact]
    public async Task A_dead_wrapper_refuses_reads_too()
    {
        using TempFolder temp = new();
        string file = temp.Combine("a.txt");
        await File.WriteAllBytesAsync(file, Content, TestContext.Current.CancellationToken);
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.CrashAfter(1));

        await Assert.ThrowsAsync<SimulatedCrashException>(() => ops.CreateDirectoryAsync(temp.Combine("d"), CancellationToken.None));

        await Assert.ThrowsAsync<SimulatedCrashException>(async () => await ops.OpenSharedReadAsync(file, CancellationToken.None));
    }

    [Fact]
    public async Task FailBefore_2_keeps_the_process_alive_so_the_rollback_runs()
    {
        using TempFolder temp = new();
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.FailBefore(2));

        IOException error = await Assert.ThrowsAsync<IOException>(() => RunTrivialAsync(ops, temp.Root));

        Assert.Equal("Injected failure at call 2", error.Message);
        Assert.True(ops.Triggered);
        Assert.False(File.Exists(Staging(temp)));

        // The rollback was call 3 and reached the wrapper, which is alive after an ordinary error.
        Assert.Equal(["CreateDirectoryAsync", "WriteNewAsync", "DeleteFileAsync"], ops.CallLog.Select(entry => entry.Member));
    }

    [Fact]
    public async Task FailBefore_3_hits_the_last_call_and_the_rollback_removes_the_staging_file()
    {
        using TempFolder temp = new();
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.FailBefore(3));

        await Assert.ThrowsAsync<IOException>(() => RunTrivialAsync(ops, temp.Root));

        Assert.Equal("PublishNewAsync", ops.CallLog[2].Member);
        Assert.False(File.Exists(Final(temp)));
        Assert.False(File.Exists(Staging(temp)));
    }

    [Fact]
    public async Task FailBefore_4_never_triggers_and_the_run_completes()
    {
        using TempFolder temp = new();
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.FailBefore(4));

        await RunTrivialAsync(ops, temp.Root);

        Assert.False(ops.Triggered);
        Assert.Equal(3, ops.MutatingCalls);
        Assert.True(File.Exists(Final(temp)));
    }

    [Fact]
    public async Task The_harness_reports_three_calls_and_asserts_after_every_run()
    {
        TempFolder? temp = null;
        List<int> asserted = [];
        try
        {
            int calls = await FaultHarness.ForEachCallIndexAsync(
                planFor: n =>
                {
                    temp?.Dispose();
                    temp = new TempFolder();
                    return FaultPlan.CrashAfter(n);
                },
                runOnce: ops => RunTrivialAsync(ops, temp!.Root),
                assertAfter: (n, ops) =>
                {
                    asserted.Add(n);
                    Assert.Equal(n <= 3, ops.Triggered);
                    Assert.Equal(n >= 3, File.Exists(Final(temp!)));
                    return Task.CompletedTask;
                },
                real: Real(),
                maxCalls: 10);

            Assert.Equal(3, calls);
            Assert.Equal([1, 2, 3, 4], asserted);
        }
        finally
        {
            temp?.Dispose();
        }
    }

    [Fact]
    public async Task The_harness_fails_when_the_operation_always_triggers()
    {
        using TempFolder temp = new();

        await Assert.ThrowsAsync<InvalidOperationException>(() => FaultHarness.ForEachCallIndexAsync(
            planFor: n => FaultPlan.FailBefore(1),
            runOnce: async ops =>
            {
                try
                {
                    await ops.CreateDirectoryAsync(temp.Combine("x"), CancellationToken.None);
                }
                catch (IOException)
                {
                    // The operation swallows the injected failure and finishes.
                }
            },
            assertAfter: (_, _) => Task.CompletedTask,
            real: Real(),
            maxCalls: 3));
    }

    [Fact]
    public async Task An_operation_with_zero_mutating_calls_is_run_once_and_reported_as_0_calls()
    {
        int runs = 0;

        int calls = await FaultHarness.ForEachCallIndexAsync(
            planFor: n => FaultPlan.CrashAfter(n),
            runOnce: _ =>
            {
                runs++;
                return Task.CompletedTask;
            },
            assertAfter: (_, _) => Task.CompletedTask,
            real: Real(),
            maxCalls: 5);

        Assert.Equal(0, calls);
        Assert.Equal(1, runs);
    }

    [Fact]
    public async Task CallLog_indices_run_from_1_in_invocation_order_and_OpenSharedRead_takes_none()
    {
        using TempFolder temp = new();
        string existing = temp.Combine("existing.txt");
        await File.WriteAllBytesAsync(existing, Content, TestContext.Current.CancellationToken);
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.None);

        await ops.CreateDirectoryAsync(temp.Combine("a"), CancellationToken.None);
        await using (Stream read = await ops.OpenSharedReadAsync(existing, CancellationToken.None))
        {
            Assert.Equal(1, read.ReadByte());
        }

        await ops.WriteNewAsync(temp.Combine("a", "one"), Content, CancellationToken.None);
        await ops.DeleteFileAsync(temp.Combine("a", "one"), CancellationToken.None);

        Assert.Equal([1, 2, 3], ops.CallLog.Select(entry => entry.Index));
        Assert.Equal(["CreateDirectoryAsync", "WriteNewAsync", "DeleteFileAsync"], ops.CallLog.Select(entry => entry.Member));
        Assert.Equal([temp.Combine("a", "one")], ops.CallLog[1].Paths);
        Assert.Equal(3, ops.MutatingCalls);
        Assert.False(ops.Triggered);
    }

    [Fact]
    public async Task Parallel_calls_get_distinct_indices_one_triggers_and_every_call_after_the_crash_throws()
    {
        using TempFolder temp = new();
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.CrashAfter(8));

        Task<Exception?>[] calls =
        [
            .. Enumerable.Range(0, 16).Select(async i =>
            {
                try
                {
                    await ops.WriteNewAsync(temp.Combine($"f{i}"), Content, CancellationToken.None);
                    return null;
                }
                catch (Exception ex) when (ex is IOException or SimulatedCrashException)
                {
                    return ex;
                }
            }),
        ];
        Exception?[] outcomes = await Task.WhenAll(calls);

        Assert.True(ops.Triggered);
        Assert.Equal(Enumerable.Range(1, 8), ops.CallLog.Select(entry => entry.Index));
        Assert.Equal(7, outcomes.Count(outcome => outcome is null));
        Assert.All(outcomes.Where(outcome => outcome is not null), outcome => Assert.IsType<SimulatedCrashException>(outcome));
        Assert.Equal(8, Directory.GetFiles(temp.Root).Length);

        // Once dead, a later call throws and writes nothing.
        await Assert.ThrowsAsync<SimulatedCrashException>(() => ops.WriteNewAsync(temp.Combine("late"), Content, CancellationToken.None));
        Assert.False(File.Exists(temp.Combine("late")));
    }

    [Fact]
    public async Task Tear_on_WriteNew_leaves_a_half_length_file_and_a_dead_wrapper()
    {
        using TempFolder temp = new();
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.Tear(1));
        string file = temp.Combine("torn.bin");

        await Assert.ThrowsAsync<SimulatedCrashException>(() => ops.WriteNewAsync(file, new byte[10], CancellationToken.None));

        Assert.True(ops.Triggered);
        Assert.Equal(5, new FileInfo(file).Length);
        await Assert.ThrowsAsync<SimulatedCrashException>(() => ops.DeleteFileAsync(file, CancellationToken.None));
        Assert.True(File.Exists(file));
    }

    [Fact]
    public async Task Tear_on_PublishNew_truncates_the_published_target_as_pessimistic_stress()
    {
        using TempFolder temp = new();
        string staging = temp.Combine("staging");
        string final = temp.Combine("final");
        await File.WriteAllBytesAsync(staging, new byte[8], TestContext.Current.CancellationToken);
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.Tear(1));

        await Assert.ThrowsAsync<SimulatedCrashException>(() => ops.PublishNewAsync(staging, final, CancellationToken.None));

        Assert.False(File.Exists(staging));
        Assert.Equal(4, new FileInfo(final).Length);
    }

    [Fact]
    public async Task Tear_on_ExtractArchive_deletes_every_second_file_of_the_destination_in_ordinal_order()
    {
        using TempFolder temp = new();
        string archive = temp.Combine("a.zip");
        MakeZip(archive, "a.txt", "b.txt", "c.txt", "d.txt");
        string destination = temp.Combine("restored");
        DateTime stamp = new(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        ExtractionPlan plan = new(
            [.. PlannedNames.Select(name => new ExtractionEntry(ArchiveEntryPath.Validate(name).Value!, stamp, Content.Length))],
            []);
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.Tear(1));

        await Assert.ThrowsAsync<SimulatedCrashException>(() => ops.ExtractArchiveAsync(archive, destination, plan, null, CancellationToken.None));

        Assert.Equal(["a.txt", "c.txt"], Directory.EnumerateFiles(destination).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Tear_on_a_member_without_output_files_only_kills_the_process()
    {
        using TempFolder temp = new();
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.Tear(1));

        await Assert.ThrowsAsync<SimulatedCrashException>(() => ops.CreateDirectoryAsync(temp.Combine("d"), CancellationToken.None));

        Assert.True(Directory.Exists(temp.Combine("d")));
        Assert.True(ops.Triggered);
    }

    [Fact]
    public async Task CancelAfter_2_cancels_before_call_3_and_the_wrapper_stays_alive()
    {
        using TempFolder temp = new();
        using CancellationTokenSource cts = new();
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.CancelAfter(2, cts));
        string staging = Staging(temp);

        await ops.CreateDirectoryAsync(temp.Combine("out"), cts.Token);
        Assert.False(cts.IsCancellationRequested);
        await ops.WriteNewAsync(staging, Content, cts.Token);

        Assert.True(cts.IsCancellationRequested);
        Assert.True(ops.Triggered);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ops.PublishNewAsync(staging, Final(temp), cts.Token));
        Assert.True(File.Exists(staging));
        Assert.False(File.Exists(Final(temp)));

        // Alive: cleanup that ignores the cancelled token still reaches the disk.
        await ops.DeleteFileAsync(staging, CancellationToken.None);
        Assert.False(File.Exists(staging));
    }

    [Fact]
    public async Task RunAfter_1_runs_its_side_effect_once_after_call_1_and_call_2_still_reaches_the_inner_implementation()
    {
        using TempFolder temp = new();
        int runs = 0;
        bool folderExistedWhenItRan = false;
        string folder = temp.Combine("out");
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.RunAfter(1, () =>
        {
            runs++;
            folderExistedWhenItRan = Directory.Exists(folder);
        }));

        await ops.CreateDirectoryAsync(folder, CancellationToken.None);

        Assert.Equal(1, runs);
        Assert.True(folderExistedWhenItRan);
        Assert.True(ops.Triggered);

        await ops.WriteNewAsync(Path.Combine(folder, "staging"), Content, CancellationToken.None);
        await ops.DeleteFileAsync(Path.Combine(folder, "staging"), CancellationToken.None);

        Assert.Equal(1, runs);
        Assert.Equal(3, ops.MutatingCalls);
        Assert.False(File.Exists(Path.Combine(folder, "staging")));
    }

    [Fact]
    public async Task OnRead_runs_its_side_effect_once_before_the_first_matching_open_and_that_open_still_returns_the_bytes()
    {
        using TempFolder temp = new();
        string watched = temp.Combine("watched");
        Directory.CreateDirectory(watched);
        string inside = Path.Combine(watched, "slot.sav");
        string outside = temp.Combine("other.sav");
        await File.WriteAllBytesAsync(inside, Content, TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(outside, Content, TestContext.Current.CancellationToken);
        List<string> order = [];
        FaultInjectingFileOperations ops = new(Real(), FaultPlan.OnRead(watched, () => order.Add("side effect")));

        await using (Stream other = await ops.OpenSharedReadAsync(outside, CancellationToken.None))
        {
            order.Add("open other");
        }

        Assert.DoesNotContain("side effect", order);
        Assert.False(ops.Triggered);

        byte[] read;
        await using (Stream first = await ops.OpenSharedReadAsync(inside, CancellationToken.None))
        {
            order.Add("open watched");
            using MemoryStream copy = new();
            await first.CopyToAsync(copy, TestContext.Current.CancellationToken);
            read = copy.ToArray();
        }

        await using (Stream second = await ops.OpenSharedReadAsync(inside, CancellationToken.None))
        {
            order.Add("open watched again");
        }

        Assert.Equal(["open other", "side effect", "open watched", "open watched again"], order);
        Assert.Equal(Content, read);
        Assert.True(ops.Triggered);
        Assert.Equal(0, ops.MutatingCalls);
    }

    private static void MakeZip(string path, params string[] names)
    {
        using ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (string name in names)
        {
            using Stream stream = zip.CreateEntry(name).Open();
            stream.Write(Content);
        }
    }
}
