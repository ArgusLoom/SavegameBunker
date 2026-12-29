using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Acceptance.World;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Tests.IO;

/// <summary>
/// CONT-08: the real <see cref="IFileOperations"/> on a real folder. The lock retry runs on a fake
/// clock and never sleeps; the archive members never trust entry names or ZIP times (T-02-25 to T-02-27).
/// Windows-only cases skip elsewhere with the <c>platform:</c> reason vocabulary.
/// </summary>
public sealed class PhysicalFileOperationsTests : IDisposable
{
    private static readonly byte[] Alpha = Encoding.UTF8.GetBytes("alpha save data");
    private static readonly byte[] Beta = [.. Enumerable.Range(0, 200_000).Select(i => (byte)(i % 251))];

    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private static ArchiveEntryPath Entry(string name) => ArchiveEntryPath.Validate(name).Value!;

    private static void RequireWindowsLock()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock an exclusive handle blocks other opens only on Windows");
        }
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (int i = 0; i < 2000 && !condition(); i++)
        {
            await Task.Delay(5);
        }

        Assert.True(condition(), "The condition was not met within 10 seconds.");
    }

    // ---- bounded retry -------------------------------------------------------------------------

    [Fact]
    public async Task DeleteFile_on_a_held_file_waits_one_retry_delay_on_the_fake_clock_then_succeeds()
    {
        RequireWindowsLock();
        CountingTimeProvider clock = new();
        PhysicalFileOperations ops = new(clock);
        string file = _temp.Combine("held.txt");
        await File.WriteAllBytesAsync(file, Alpha, TestContext.Current.CancellationToken);

        FileStream hold = new(file, FileMode.Open, FileAccess.Read, FileShare.None);
        Task delete = ops.DeleteFileAsync(file, CancellationToken.None);
        await WaitForAsync(() => clock.TimersCreated == 1);

        Assert.False(delete.IsCompleted);
        await hold.DisposeAsync();
        clock.Advance(PhysicalFileOperations.RetryDelay);
        await delete;

        Assert.False(File.Exists(file));
        Assert.Equal(1, clock.TimersCreated);
    }

    [Fact]
    public async Task A_lock_that_is_never_released_propagates_the_original_IOException_after_the_fixed_attempt_count()
    {
        RequireWindowsLock();
        CountingTimeProvider clock = new();
        PhysicalFileOperations ops = new(clock);
        string file = _temp.Combine("held.txt");
        await File.WriteAllBytesAsync(file, Alpha, TestContext.Current.CancellationToken);

        using FileStream hold = new(file, FileMode.Open, FileAccess.Read, FileShare.None);
        Task delete = ops.DeleteFileAsync(file, CancellationToken.None);
        for (int retry = 1; retry < PhysicalFileOperations.MaxAttempts; retry++)
        {
            await WaitForAsync(() => clock.TimersCreated == retry);
            clock.Advance(PhysicalFileOperations.RetryDelay);
        }

        IOException error = await Assert.ThrowsAsync<IOException>(() => delete);

        Assert.Equal(unchecked((int)0x80070020), error.HResult);
        Assert.Equal(PhysicalFileOperations.MaxAttempts - 1, clock.TimersCreated);
        Assert.True(File.Exists(file));
    }

    [Fact]
    public async Task A_non_sharing_error_fails_at_once_without_a_delay()
    {
        CountingTimeProvider clock = new();
        PhysicalFileOperations ops = new(clock);
        string source = _temp.Combine("src");
        Directory.CreateDirectory(source);

        await Assert.ThrowsAsync<DirectoryNotFoundException>(
            () => ops.MoveDirectoryAsync(source, _temp.Combine("no-such-parent", "dst"), CancellationToken.None));
        await Assert.ThrowsAnyAsync<Exception>(
            () => ops.DeleteFileAsync(source, CancellationToken.None));

        Assert.Equal(0, clock.TimersCreated);
    }

    [Fact]
    public async Task PublishNew_on_a_held_source_waits_one_retry_delay_then_moves_without_replacing()
    {
        RequireWindowsLock();
        CountingTimeProvider clock = new();
        PhysicalFileOperations ops = new(clock);
        string staging = _temp.Combine("staging.zip.tmp");
        string target = _temp.Combine("final.zip");
        await File.WriteAllBytesAsync(staging, Alpha, TestContext.Current.CancellationToken);

        FileStream hold = new(staging, FileMode.Open, FileAccess.Read, FileShare.None);
        Task publish = ops.PublishNewAsync(staging, target, CancellationToken.None);
        await WaitForAsync(() => clock.TimersCreated == 1);

        Assert.False(publish.IsCompleted);
        await hold.DisposeAsync();
        clock.Advance(PhysicalFileOperations.RetryDelay);
        await publish;

        Assert.False(File.Exists(staging));
        Assert.Equal(Alpha, await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken));
        Assert.Equal(1, clock.TimersCreated);
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-069")]
    public async Task ReplaceFile_on_a_held_target_waits_one_retry_delay_then_replaces()
    {
        RequireWindowsLock();
        CountingTimeProvider clock = new();
        PhysicalFileOperations ops = new(clock);
        string temp = _temp.Combine(".games.json.tmp");
        string target = _temp.Combine("games.json");
        await File.WriteAllBytesAsync(temp, Beta, TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(target, Alpha, TestContext.Current.CancellationToken);

        FileStream hold = new(target, FileMode.Open, FileAccess.Read, FileShare.Read);
        Task replace = ops.ReplaceFileAsync(temp, target, CancellationToken.None);
        await WaitForAsync(() => clock.TimersCreated == 1 || replace.IsCompleted);

        Assert.False(replace.IsCompleted);
        await hold.DisposeAsync();
        clock.Advance(PhysicalFileOperations.RetryDelay);
        await replace;

        Assert.False(File.Exists(temp));
        Assert.Equal(Beta, await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Behavior", "BHV-CATALOG-069")]
    public void A_replace_that_has_removed_the_target_is_finished_by_a_move_also_in_a_later_try()
    {
        List<string> calls = [];
        Action step = PhysicalFileOperations.ReplaceStep(
            () =>
            {
                calls.Add("replace");
                throw new IOException("The replacement file could not be renamed.", unchecked((int)0x80070498));
            },
            () =>
            {
                calls.Add("move");
                if (calls.Count == 2)
                {
                    throw new IOException("held", unchecked((int)0x80070020));
                }
            });

        Assert.Throws<IOException>(step);
        step();

        Assert.Equal(["replace", "move", "move"], calls);
    }

    [Fact]
    public async Task CopyNew_on_an_exclusively_held_source_waits_one_retry_delay_then_copies()
    {
        RequireWindowsLock();
        CountingTimeProvider clock = new();
        PhysicalFileOperations ops = new(clock);
        string source = _temp.Combine("held.zip");
        string target = _temp.Combine("copy.zip");
        await File.WriteAllBytesAsync(source, Alpha, TestContext.Current.CancellationToken);

        FileStream hold = new(source, FileMode.Open, FileAccess.Read, FileShare.None);
        Task copy = ops.CopyNewAsync(source, target, progress: null, CancellationToken.None);
        await WaitForAsync(() => clock.TimersCreated == 1);

        Assert.False(copy.IsCompleted);
        await hold.DisposeAsync();
        clock.Advance(PhysicalFileOperations.RetryDelay);
        await copy;

        Assert.Equal(Alpha, await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken));
        Assert.True(File.Exists(source));
    }

    [Fact]
    public async Task Cancellation_during_the_retry_delay_stops_the_call()
    {
        RequireWindowsLock();
        CountingTimeProvider clock = new();
        PhysicalFileOperations ops = new(clock);
        string file = _temp.Combine("held.txt");
        await File.WriteAllBytesAsync(file, Alpha, TestContext.Current.CancellationToken);
        using CancellationTokenSource cts = new();

        using FileStream hold = new(file, FileMode.Open, FileAccess.Read, FileShare.None);
        Task delete = ops.DeleteFileAsync(file, cts.Token);
        await WaitForAsync(() => clock.TimersCreated == 1);
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => delete);
    }

    // ---- folder-move retry set (RST-12, D-03) -------------------------------------------------

    // A file held open inside a folder fails Directory.Move with access denied (0x80070005), not a sharing violation:
    // the probe of plan 05-01 pinned that value, and the folder-move set keys on it.
    private static FileStream HoldInside(string folder) =>
        new(Path.Combine(folder, "slot.sav"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-060")]
    public async Task MoveDirectory_on_a_folder_with_a_held_file_waits_one_retry_delay_then_moves()
    {
        RequireWindowsLock();
        CountingTimeProvider clock = new();
        PhysicalFileOperations ops = new(clock);
        string source = _temp.Combine("live");
        string target = _temp.Combine("aside");
        Directory.CreateDirectory(source);
        await File.WriteAllBytesAsync(Path.Combine(source, "slot.sav"), Alpha, TestContext.Current.CancellationToken);

        FileStream hold = HoldInside(source);
        Task move = ops.MoveDirectoryAsync(source, target, CancellationToken.None);
        await WaitForAsync(() => clock.TimersCreated == 1);

        Assert.False(move.IsCompleted);
        await hold.DisposeAsync();
        clock.Advance(PhysicalFileOperations.RetryDelay);
        await move;

        Assert.False(Directory.Exists(source));
        Assert.Equal(Alpha, await File.ReadAllBytesAsync(Path.Combine(target, "slot.sav"), TestContext.Current.CancellationToken));
        Assert.Equal(1, clock.TimersCreated);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-060")]
    public async Task A_folder_hold_that_is_never_released_propagates_the_original_IOException_and_leaves_the_folder_at_its_source()
    {
        RequireWindowsLock();
        CountingTimeProvider clock = new();
        PhysicalFileOperations ops = new(clock);
        string source = _temp.Combine("live");
        string target = _temp.Combine("aside");
        Directory.CreateDirectory(source);
        await File.WriteAllBytesAsync(Path.Combine(source, "slot.sav"), Alpha, TestContext.Current.CancellationToken);

        using FileStream hold = HoldInside(source);
        Task move = ops.MoveDirectoryAsync(source, target, CancellationToken.None);
        for (int retry = 1; retry < PhysicalFileOperations.MaxAttempts; retry++)
        {
            await WaitForAsync(() => clock.TimersCreated == retry);
            clock.Advance(PhysicalFileOperations.RetryDelay);
        }

        IOException error = await Assert.ThrowsAsync<IOException>(() => move);

        Assert.Equal(unchecked((int)0x80070005), error.HResult);
        Assert.Equal(PhysicalFileOperations.MaxAttempts - 1, clock.TimersCreated);
        Assert.True(File.Exists(Path.Combine(source, "slot.sav")));
        Assert.False(Directory.Exists(target));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-060")]
    public async Task DeleteFile_on_an_access_denied_condition_still_fails_at_once_and_the_shared_set_did_not_grow()
    {
        CountingTimeProvider clock = new();
        PhysicalFileOperations ops = new(clock);
        string folder = _temp.Combine("not-a-file");
        Directory.CreateDirectory(folder);

        // File.Delete on a folder is "access denied" (0x80070005 on Windows) and an UnauthorizedAccessException:
        // the file-delete set is still the two sharing codes, so this never waits (an IOException with 0x5 would not).
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => ops.DeleteFileAsync(folder, CancellationToken.None));

        Assert.Equal(0, clock.TimersCreated);
        Assert.True(Directory.Exists(folder));
        Assert.Equal(
            new[] { unchecked((int)0x80070020), unchecked((int)0x80070021) }.Order(),
            PhysicalFileOperations.TransientLockHResults.Order());
    }

    [Theory]
    [Trait("Behavior", "BHV-RESTORE-060")]
    [InlineData(0x80070005u, true)]
    [InlineData(0x80070020u, true)]
    [InlineData(0x80070021u, true)]
    [InlineData(0x00000005u, true)]
    [InlineData(0x80070003u, false)]
    [InlineData(0x800700B7u, false)]
    [InlineData(0x80004005u, false)]
    [InlineData(0x00050000u, false)]
    public void The_folder_move_classifier_compares_the_low_16_bits_of_the_HResult_and_nothing_else(uint hResult, bool transient)
    {
        // The message names a retryable code in every case: only the HResult may decide (RST-12 precision).
        IOException exception = new("The process cannot access the file because it is being used by another process (0x80070020).", unchecked((int)hResult));

        Assert.Equal(transient, PhysicalFileOperations.IsTransientFolderMoveLock(exception));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-063")]
    public async Task MoveDirectory_onto_an_existing_non_empty_folder_fails_on_every_host_and_the_empty_case_is_recorded()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string emptySource = _temp.Combine("source-a");
        string fullSource = _temp.Combine("source-b");
        string emptyTarget = _temp.Combine("target-empty");
        string fullTarget = _temp.Combine("target-full");
        foreach (string folder in new[] { emptySource, fullSource, emptyTarget, fullTarget })
        {
            Directory.CreateDirectory(folder);
        }

        await File.WriteAllBytesAsync(Path.Combine(emptySource, "slot.sav"), Alpha, TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(Path.Combine(fullSource, "slot.sav"), Alpha, TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(Path.Combine(fullTarget, "other.sav"), Beta, TestContext.Current.CancellationToken);

        Exception? onEmpty = await Record.ExceptionAsync(() => ops.MoveDirectoryAsync(emptySource, emptyTarget, CancellationToken.None));
        Exception? onFull = await Record.ExceptionAsync(() => ops.MoveDirectoryAsync(fullSource, fullTarget, CancellationToken.None));

        string recorded = $"empty target: {Describe(onEmpty)}; non-empty target: {Describe(onFull)}";
        TestContext.Current.TestOutputHelper!.WriteLine(recorded);

        // The move-in of a restore must fail on a recreated live folder that holds a file, on Windows and Linux alike.
        Assert.IsAssignableFrom<IOException>(onFull);
        Assert.True(File.Exists(Path.Combine(fullSource, "slot.sav")));
        Assert.Equal(Beta, await File.ReadAllBytesAsync(Path.Combine(fullTarget, "other.sav"), TestContext.Current.CancellationToken));
        // Recorded on both legs (research A5): .NET refuses an existing target before the OS is asked, so the empty
        // folder fails like the full one on Windows and on Linux, although rename(2) alone would replace an empty folder.
        Assert.Equal("empty target: System.IO.IOException; non-empty target: System.IO.IOException", recorded);

        static string Describe(Exception? exception) => exception?.GetType().FullName ?? "success";
    }

    // ---- simple members ------------------------------------------------------------------------

    [Fact]
    public async Task Existing_target_makes_WriteNew_PublishNew_and_CopyNew_fail()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string existing = _temp.Combine("existing.txt");
        string other = _temp.Combine("other.txt");
        await File.WriteAllBytesAsync(existing, Alpha, TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(other, Beta, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<IOException>(() => ops.WriteNewAsync(existing, Beta, CancellationToken.None));
        await Assert.ThrowsAsync<IOException>(() => ops.PublishNewAsync(other, existing, CancellationToken.None));
        await Assert.ThrowsAsync<IOException>(() => ops.CopyNewAsync(other, existing, progress: null, CancellationToken.None));

        Assert.Equal(Alpha, await File.ReadAllBytesAsync(existing, TestContext.Current.CancellationToken));
        Assert.True(File.Exists(other));
    }

    [Fact]
    public async Task CopyNew_keeps_the_source_bytes_and_last_write_time()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string source = _temp.Combine("src.zip");
        string target = _temp.Combine("dst.zip");
        await File.WriteAllBytesAsync(source, Beta, TestContext.Current.CancellationToken);
        DateTime stamp = new(2021, 3, 4, 5, 6, 8, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(source, stamp);

        await ops.CopyNewAsync(source, target, progress: null, CancellationToken.None);

        Assert.Equal(Beta, await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(target));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-348")]
    public async Task CopyNew_through_the_interface_reports_growing_byte_counts_that_end_at_the_source_length()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string source = _temp.Combine("big.zip");
        string target = _temp.Combine("big-copy.zip");
        await File.WriteAllBytesAsync(source, Beta, TestContext.Current.CancellationToken);
        RecordingProgress progress = new();

        await ops.CopyNewAsync(source, target, progress, CancellationToken.None);

        Assert.True(progress.Values.Count > 1, "A source larger than the copy buffer reports more than once.");
        Assert.Equal(progress.Values.Order().ToList(), progress.Values);
        Assert.Equal(Beta.Length, progress.Values[^1]);
        Assert.Equal(Beta, await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CopyNew_cancels_inside_the_copy_not_only_before_it_starts()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string source = _temp.Combine("big.zip");
        string target = _temp.Combine("big-copy.zip");
        await File.WriteAllBytesAsync(source, Beta, TestContext.Current.CancellationToken);
        using CancellationTokenSource cts = new();
        CancelingProgress progress = new(cts, afterBytes: 1);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ops.CopyNewAsync(source, target, progress, cts.Token));

        Assert.True(new FileInfo(target).Length < Beta.Length, "The cancel must stop the copy part-way, not after it.");
    }

    [Fact]
    public async Task DeleteFile_removes_a_read_only_file_like_DeleteDirectory_does()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string file = _temp.Combine("ro.zip.tmp");
        await File.WriteAllBytesAsync(file, Alpha, TestContext.Current.CancellationToken);
        File.SetAttributes(file, FileAttributes.ReadOnly);

        await ops.DeleteFileAsync(file, CancellationToken.None);

        Assert.False(File.Exists(file));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-344")]
    public async Task DeleteFile_that_fails_on_a_read_only_file_puts_the_read_only_flag_back()
    {
        RequireWindowsLock();
        CountingTimeProvider clock = new();
        PhysicalFileOperations ops = new(clock);
        string file = _temp.Combine("kept.zip");
        await File.WriteAllBytesAsync(file, Alpha, TestContext.Current.CancellationToken);
        File.SetAttributes(file, FileAttributes.ReadOnly);

        using (FileStream hold = new(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Task delete = ops.DeleteFileAsync(file, CancellationToken.None);
            for (int retry = 1; retry < PhysicalFileOperations.MaxAttempts; retry++)
            {
                await WaitForAsync(() => clock.TimersCreated == retry);
                clock.Advance(PhysicalFileOperations.RetryDelay);
            }

            await Assert.ThrowsAsync<IOException>(() => delete);
        }

        Assert.True(File.Exists(file));
        Assert.True(File.GetAttributes(file).HasFlag(FileAttributes.ReadOnly), "A delete that did not happen must keep the user's read-only flag.");
    }

    [Fact]
    public async Task CreateDirectory_and_the_deletes_are_idempotent()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string folder = _temp.Combine("a", "b");

        await ops.CreateDirectoryAsync(folder, CancellationToken.None);
        await ops.CreateDirectoryAsync(folder, CancellationToken.None);
        await ops.DeleteFileAsync(_temp.Combine("missing.txt"), CancellationToken.None);
        await ops.DeleteFileAsync(_temp.Combine("no-folder", "missing.txt"), CancellationToken.None);
        await ops.DeleteDirectoryAsync(_temp.Combine("missing-folder"), CancellationToken.None);

        Assert.True(Directory.Exists(folder));
    }

    [Fact]
    public async Task WriteDurable_replaces_and_AppendLine_writes_utf8_without_bom_and_crlf()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string durable = _temp.Combine("durable.bin");
        string log = _temp.Combine("log.txt");

        await ops.WriteDurableAsync(durable, Beta, CancellationToken.None);
        await ops.WriteDurableAsync(durable, Alpha, CancellationToken.None);
        await ops.AppendLineAsync(log, "first ä", CancellationToken.None);
        await ops.AppendLineAsync(log, "second", CancellationToken.None);

        Assert.Equal(Alpha, await File.ReadAllBytesAsync(durable, TestContext.Current.CancellationToken));
        Assert.Equal(
            Encoding.UTF8.GetBytes("first ä\r\nsecond\r\n"),
            await File.ReadAllBytesAsync(log, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReplaceFile_swaps_content_and_removes_the_source()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string target = _temp.Combine("catalog.json");
        string temp = _temp.Combine("catalog.json.tmp");
        await File.WriteAllBytesAsync(target, Alpha, TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(temp, Beta, TestContext.Current.CancellationToken);

        await ops.ReplaceFileAsync(temp, target, CancellationToken.None);

        Assert.Equal(Beta, await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken));
        Assert.False(File.Exists(temp));
        Assert.Single(Directory.GetFiles(_temp.Root));
    }

    [Fact]
    public async Task OpenSharedRead_reads_a_file_that_a_writer_holds_open()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string file = _temp.Combine("live.sav");
        await File.WriteAllBytesAsync(file, Alpha, TestContext.Current.CancellationToken);

        using FileStream writer = new(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        await using Stream read = await ops.OpenSharedReadAsync(file, CancellationToken.None);
        using MemoryStream copy = new();
        await read.CopyToAsync(copy, TestContext.Current.CancellationToken);

        Assert.Equal(Alpha, copy.ToArray());
    }

    // ---- DeleteDirectory and MoveDirectory -----------------------------------------------------

    [Fact]
    public async Task DeleteDirectory_removes_a_tree_with_a_read_only_file()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string tree = _temp.Combine("tree");
        Directory.CreateDirectory(Path.Combine(tree, "sub", "deeper"));
        string readOnly = Path.Combine(tree, "sub", "deeper", "ro.txt");
        await File.WriteAllBytesAsync(readOnly, Alpha, TestContext.Current.CancellationToken);
        File.SetAttributes(readOnly, FileAttributes.ReadOnly);
        await File.WriteAllBytesAsync(Path.Combine(tree, "plain.txt"), Beta, TestContext.Current.CancellationToken);

        await ops.DeleteDirectoryAsync(tree, CancellationToken.None);

        Assert.False(Directory.Exists(tree));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-061")]
    public async Task DeleteDirectory_removes_a_tree_with_a_read_only_subfolder_and_a_read_only_file_inside_it()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string tree = _temp.Combine("tree");
        string subfolder = Path.Combine(tree, "sub");
        Directory.CreateDirectory(subfolder);
        string file = Path.Combine(subfolder, "ro.txt");
        await File.WriteAllBytesAsync(file, Alpha, TestContext.Current.CancellationToken);
        File.SetAttributes(file, FileAttributes.ReadOnly);
        File.SetAttributes(subfolder, File.GetAttributes(subfolder) | FileAttributes.ReadOnly);

        await ops.DeleteDirectoryAsync(tree, CancellationToken.None);

        Assert.False(Directory.Exists(tree));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-061")]
    public async Task DeleteDirectory_on_a_missing_path_succeeds_and_a_second_delete_finishes_a_half_deleted_tree()
    {
        RequireWindowsLock();
        CountingTimeProvider clock = new();
        PhysicalFileOperations ops = new(clock);
        await ops.DeleteDirectoryAsync(_temp.Combine("never-existed"), CancellationToken.None);
        string tree = _temp.Combine("trash");
        Directory.CreateDirectory(tree);
        await File.WriteAllBytesAsync(Path.Combine(tree, "a.sav"), Alpha, TestContext.Current.CancellationToken);
        string held = Path.Combine(tree, "b.sav");
        await File.WriteAllBytesAsync(held, Alpha, TestContext.Current.CancellationToken);

        FileStream hold = new(held, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Task first = ops.DeleteDirectoryAsync(tree, CancellationToken.None);
        for (int retry = 1; retry < PhysicalFileOperations.MaxAttempts; retry++)
        {
            await WaitForAsync(() => clock.TimersCreated == retry);
            clock.Advance(PhysicalFileOperations.RetryDelay);
        }

        await Assert.ThrowsAsync<IOException>(() => first);
        Assert.True(File.Exists(held));
        await hold.DisposeAsync();
        await ops.DeleteDirectoryAsync(tree, CancellationToken.None);

        Assert.False(Directory.Exists(tree));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-164")]
    public void DeleteTree_needs_no_more_stack_for_a_deep_tree()
    {
        // 1,500 levels fit into one path on Linux too; the small stack stands in for the many more that Windows allows.
        string tree = _temp.Combine("deep");
        Directory.CreateDirectory(tree + string.Concat(Enumerable.Repeat(Path.DirectorySeparatorChar + "a", 1500)));

        Thread small = new(() => PhysicalFileOperations.DeleteTree(tree), maxStackSize: 128 * 1024);
        small.Start();
        small.Join();

        Assert.False(Directory.Exists(tree));
    }

    [Fact]
    public async Task DeleteDirectory_removes_a_directory_symlink_as_a_link_and_the_outside_file_survives()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string outside = _temp.Combine("outside");
        Directory.CreateDirectory(outside);
        string keep = Path.Combine(outside, "keep.txt");
        await File.WriteAllBytesAsync(keep, Alpha, TestContext.Current.CancellationToken);
        string tree = _temp.Combine("tree");
        Directory.CreateDirectory(tree);
        await File.WriteAllBytesAsync(Path.Combine(tree, "inside.txt"), Beta, TestContext.Current.CancellationToken);
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(tree, "link"), outside);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("platform: symlink could not be created (" + ex.GetType().Name + ")");
        }

        await ops.DeleteDirectoryAsync(tree, CancellationToken.None);

        Assert.False(Directory.Exists(tree));
        Assert.Equal(Alpha, await File.ReadAllBytesAsync(keep, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DeleteDirectory_removes_a_junction_as_a_link_and_the_outside_file_survives()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: junction NTFS junctions exist only on Windows");
        }

        PhysicalFileOperations ops = new(TimeProvider.System);
        string outside = _temp.Combine("outside");
        Directory.CreateDirectory(outside);
        string keep = Path.Combine(outside, "keep.txt");
        await File.WriteAllBytesAsync(keep, Alpha, TestContext.Current.CancellationToken);
        string tree = _temp.Combine("tree");
        Directory.CreateDirectory(tree);
        string reason = CreateJunction(Path.Combine(tree, "junction"), outside);
        if (reason.Length > 0)
        {
            Assert.Skip("platform: junction " + reason);
        }

        await ops.DeleteDirectoryAsync(tree, CancellationToken.None);

        Assert.False(Directory.Exists(tree));
        Assert.Equal(Alpha, await File.ReadAllBytesAsync(keep, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task MoveDirectory_moves_a_tree_and_fails_when_the_target_exists()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string source = _temp.Combine("src");
        Directory.CreateDirectory(Path.Combine(source, "sub"));
        await File.WriteAllBytesAsync(Path.Combine(source, "sub", "a.txt"), Alpha, TestContext.Current.CancellationToken);
        string target = _temp.Combine("dst");

        await ops.MoveDirectoryAsync(source, target, CancellationToken.None);

        Assert.False(Directory.Exists(source));
        Assert.Equal(Alpha, await File.ReadAllBytesAsync(Path.Combine(target, "sub", "a.txt"), TestContext.Current.CancellationToken));

        string again = _temp.Combine("src2");
        Directory.CreateDirectory(again);
        await Assert.ThrowsAsync<IOException>(() => ops.MoveDirectoryAsync(again, target, CancellationToken.None));
    }

    // ---- CreateArchive -------------------------------------------------------------------------

    private static (string Source, ArchivePayload Payload, List<IReadOnlyList<PackedEntry>> Built) TwoFilePayload(TempFolder temp, DateTime lastWriteUtc)
    {
        string src = temp.Combine("save");
        Directory.CreateDirectory(Path.Combine(src, "dir"));
        File.WriteAllBytes(Path.Combine(src, "a.txt"), Alpha);
        File.WriteAllBytes(Path.Combine(src, "dir", "b.bin"), Beta);
        List<IReadOnlyList<PackedEntry>> built = [];
        ArchivePayload payload = new(
            [
                new ArchivePayloadEntry(Entry("a.txt"), Path.Combine(src, "a.txt"), lastWriteUtc),
                new ArchivePayloadEntry(Entry("dir/b.bin"), Path.Combine(src, "dir", "b.bin"), lastWriteUtc),
            ],
            [Entry("empty/")],
            lastWriteUtc,
            (packed, _) =>
            {
                built.Add(packed);
                return Encoding.UTF8.GetBytes("{\"entries\":" + packed.Count + "}");
            });
        return (src, payload, built);
    }

    private static List<(string Name, DateTime Digits)> ReadEntries(string zipPath)
    {
        using ZipArchive zip = ZipFile.OpenRead(zipPath);
        return [.. zip.Entries.Select(entry => (entry.FullName, entry.LastWriteTime.DateTime))];
    }

    private static string ReadEntryText(string zipPath, string entryName)
    {
        using ZipArchive zip = ZipFile.OpenRead(zipPath);
        using StreamReader reader = new(zip.GetEntry(entryName)!.Open());
        return reader.ReadToEnd();
    }

    private static DateTime ExpectedDosDigits(DateTime utc)
    {
        DateTime local = DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
        return new DateTime(local.Year, local.Month, local.Day, local.Hour, local.Minute, local.Second - (local.Second % 2), DateTimeKind.Unspecified);
    }

    [Fact]
    public async Task CreateArchive_packs_two_files_an_empty_directory_and_the_manifest_built_from_the_packed_bytes()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        DateTime stamp = new(2024, 6, 15, 10, 30, 45, DateTimeKind.Utc);
        (_, ArchivePayload payload, List<IReadOnlyList<PackedEntry>> built) = TwoFilePayload(_temp, stamp);
        string staging = _temp.Combine("out.zip.tmp");
        RecordingProgress<long> progress = new();

        await ops.CreateArchiveAsync(staging, payload, progress, CancellationToken.None);

        List<(string Name, DateTime Digits)> entries = ReadEntries(staging);
        Assert.Equal(
            ["a.txt", "dir/b.bin", "empty/", ArchivePayload.ManifestEntryName],
            entries.Select(entry => entry.Name));

        IReadOnlyList<PackedEntry> packed = Assert.Single(built);
        Assert.Equal(["a.txt", "dir/b.bin"], packed.Select(p => p.EntryPath.Value));
        Assert.Equal([(long)Alpha.Length, Beta.Length], packed.Select(p => p.Length));
        Assert.Equal(
            [Convert.ToHexStringLower(SHA256.HashData(Alpha)), Convert.ToHexStringLower(SHA256.HashData(Beta))],
            packed.Select(p => p.Sha256Hex));

        Assert.Equal("{\"entries\":2}", ReadEntryText(staging, ArchivePayload.ManifestEntryName));

        // The expectation goes through the same local-time conversion as the payload time, so the
        // test holds on a UTC runner as well as in Bangkok.
        DateTime expected = ExpectedDosDigits(stamp);
        Assert.All(entries.Where(entry => !entry.Name.EndsWith('/')), entry => Assert.Equal(expected, entry.Digits));

        long total = Alpha.Length + Beta.Length;
        Assert.Equal(total, progress.Values[^1]);
        Assert.Equal(progress.Values.Order(), progress.Values);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-262")]
    public async Task CreateArchive_skips_a_source_deleted_between_payload_and_pack_and_creates_no_entry_for_it()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        DateTime stamp = new(2024, 6, 15, 10, 30, 45, DateTimeKind.Utc);
        (string source, ArchivePayload built, _) = TwoFilePayload(_temp, stamp);
        List<(IReadOnlyList<PackedEntry> Packed, IReadOnlyList<SkippedEntry> Skipped)> seen = [];
        ArchivePayload payload = built with
        {
            BuildManifest = (packed, skipped) =>
            {
                seen.Add((packed, skipped));
                return Encoding.UTF8.GetBytes("{}");
            },
        };
        File.Delete(Path.Combine(source, "a.txt"));
        string staging = _temp.Combine("skip.zip.tmp");

        await ops.CreateArchiveAsync(staging, payload, null, CancellationToken.None);

        Assert.Equal(["dir/b.bin", "empty/", ArchivePayload.ManifestEntryName], ReadEntries(staging).Select(e => e.Name));
        (IReadOnlyList<PackedEntry> packed, IReadOnlyList<SkippedEntry> skipped) = Assert.Single(seen);
        Assert.Equal(["dir/b.bin"], packed.Select(p => p.EntryPath.Value));
        SkippedEntry skip = Assert.Single(skipped);
        Assert.Equal("a.txt", skip.EntryPath.Value);
        Assert.Equal(SavegameBunker.Core.Backup.UnreadableReason.Other, skip.Reason);
    }

    [Fact]
    public async Task CreateArchive_clamps_entry_times_to_the_ZIP_range()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string src = _temp.Combine("save");
        Directory.CreateDirectory(src);
        await File.WriteAllBytesAsync(Path.Combine(src, "old.txt"), Alpha, TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(Path.Combine(src, "future.txt"), Alpha, TestContext.Current.CancellationToken);
        ArchivePayload payload = new(
            [
                new ArchivePayloadEntry(Entry("old.txt"), Path.Combine(src, "old.txt"), new DateTime(1975, 1, 1, 12, 0, 0, DateTimeKind.Utc)),
                new ArchivePayloadEntry(Entry("future.txt"), Path.Combine(src, "future.txt"), new DateTime(2200, 1, 1, 12, 0, 0, DateTimeKind.Utc)),
            ],
            [],
            new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            (_, _) => Encoding.UTF8.GetBytes("{}"));
        string staging = _temp.Combine("clamp.zip");

        await ops.CreateArchiveAsync(staging, payload, null, CancellationToken.None);

        List<(string Name, DateTime Digits)> entries = ReadEntries(staging);
        Assert.Equal(new DateTime(1980, 1, 1, 0, 0, 0), entries.Single(e => e.Name == "old.txt").Digits);
        Assert.Equal(new DateTime(2107, 12, 31, 23, 59, 58), entries.Single(e => e.Name == "future.txt").Digits);
    }

    [Fact]
    public async Task CreateArchive_with_an_empty_payload_holds_only_the_manifest()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        ArchivePayload payload = new([], [], new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc), (packed, _) => Encoding.UTF8.GetBytes("{\"n\":" + packed.Count + "}"));
        string staging = _temp.Combine("empty.zip");

        await ops.CreateArchiveAsync(staging, payload, null, CancellationToken.None);

        Assert.Equal([ArchivePayload.ManifestEntryName], ReadEntries(staging).Select(e => e.Name));
    }

    [Fact]
    public async Task CreateArchive_fails_when_the_staging_file_exists_and_leaves_it_alone()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        (_, ArchivePayload payload, _) = TwoFilePayload(_temp, new DateTime(2024, 6, 15, 10, 30, 45, DateTimeKind.Utc));
        string staging = _temp.Combine("exists.zip");
        await File.WriteAllBytesAsync(staging, Alpha, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<IOException>(() => ops.CreateArchiveAsync(staging, payload, null, CancellationToken.None));

        Assert.Equal(Alpha, await File.ReadAllBytesAsync(staging, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CreateArchive_refuses_manifest_area_entries_and_duplicate_names_before_writing()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string src = _temp.Combine("save");
        Directory.CreateDirectory(src);
        string file = Path.Combine(src, "a.txt");
        await File.WriteAllBytesAsync(file, Alpha, TestContext.Current.CancellationToken);
        DateTime stamp = new(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Func<IReadOnlyList<PackedEntry>, IReadOnlyList<SkippedEntry>, ReadOnlyMemory<byte>> manifest = (_, _) => Encoding.UTF8.GetBytes("{}");

        ArchivePayload inManifestArea = new([new ArchivePayloadEntry(Entry(".savegamebunker/x"), file, stamp)], [], stamp, manifest);
        ArchivePayload duplicates = new(
            [new ArchivePayloadEntry(Entry("A.txt"), file, stamp), new ArchivePayloadEntry(Entry("a.txt"), file, stamp)],
            [],
            stamp,
            manifest);

        await Assert.ThrowsAsync<ArgumentException>(() => ops.CreateArchiveAsync(_temp.Combine("m.zip"), inManifestArea, null, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => ops.CreateArchiveAsync(_temp.Combine("d.zip"), duplicates, null, CancellationToken.None));

        Assert.False(File.Exists(_temp.Combine("m.zip")));
        Assert.False(File.Exists(_temp.Combine("d.zip")));
    }

    [Fact]
    public async Task CreateArchive_stops_on_cancellation()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        (_, ArchivePayload payload, _) = TwoFilePayload(_temp, new DateTime(2024, 6, 15, 10, 30, 45, DateTimeKind.Utc));
        using CancellationTokenSource cts = new();
        CancelingProgress progress = new(cts, afterBytes: Alpha.Length);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ops.CreateArchiveAsync(_temp.Combine("cancel.zip"), payload, progress, cts.Token));
    }

    // ---- ExtractArchive ------------------------------------------------------------------------

    private string MakeArchive(params (string Name, byte[] Content)[] entries)
    {
        string path = _temp.Combine("archive-" + Guid.NewGuid().ToString("N")[..6] + ".zip");
        using ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach ((string name, byte[] content) in entries)
        {
            using Stream stream = zip.CreateEntry(name).Open();
            stream.Write(content);
        }

        return path;
    }

    [Fact]
    public async Task ExtractArchive_writes_only_the_planned_entry_with_the_planned_time()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string archive = MakeArchive(("a.txt", Alpha), ("dir/b.bin", Beta), (ArchivePayload.ManifestEntryName, Alpha));
        string destination = _temp.Combine("restored");
        DateTime stamp = new(2023, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        ExtractionPlan plan = new([new ExtractionEntry(Entry("dir/b.bin"), stamp, Beta.Length)], []);
        RecordingProgress<long> progress = new();

        await ops.ExtractArchiveAsync(archive, destination, plan, progress, CancellationToken.None);

        string[] files = [.. Directory.EnumerateFiles(destination, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(destination, f).Replace('\\', '/'))];
        Assert.Equal(["dir/b.bin"], files);
        Assert.Equal(Beta, await File.ReadAllBytesAsync(Path.Combine(destination, "dir", "b.bin"), TestContext.Current.CancellationToken));
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(Path.Combine(destination, "dir", "b.bin")));
        Assert.Equal(Beta.Length, progress.Values[^1]);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-155")]
    public async Task ExtractArchive_sets_the_first_time_Windows_can_hold_instead_of_leaving_the_time_of_the_extraction()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string archive = MakeArchive(("a.txt", Alpha));
        string destination = _temp.Combine("restored");
        DateTime stamp = new(1601, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        await ops.ExtractArchiveAsync(archive, destination, new ExtractionPlan([new ExtractionEntry(Entry("a.txt"), stamp, Alpha.Length)], []), null, CancellationToken.None);

        Assert.Equal(stamp.AddTicks(1), PhysicalFileOperations.Settable(stamp));
        Assert.Equal(stamp.AddTicks(2), PhysicalFileOperations.Settable(stamp.AddTicks(2)));

        // Other file systems cannot hold a time that early. The check of the extracted files allows 2 seconds.
        if (OperatingSystem.IsWindows())
        {
            Assert.True((File.GetLastWriteTimeUtc(Path.Combine(destination, "a.txt")) - stamp).Duration() < TimeSpan.FromSeconds(2));
        }
    }

    [Fact]
    public async Task ExtractArchive_creates_planned_empty_directories()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string archive = MakeArchive(("a.txt", Alpha));
        string destination = _temp.Combine("restored");
        ExtractionPlan plan = new([new ExtractionEntry(Entry("a.txt"), new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc), Alpha.Length)], [Entry("saves/empty/")]);

        await ops.ExtractArchiveAsync(archive, destination, plan, null, CancellationToken.None);

        Assert.True(Directory.Exists(Path.Combine(destination, "saves", "empty")));
        Assert.True(File.Exists(Path.Combine(destination, "a.txt")));
    }

    [Fact]
    public async Task ExtractArchive_refuses_a_plan_that_names_the_manifest_before_any_write()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string archive = MakeArchive(("a.txt", Alpha), (ArchivePayload.ManifestEntryName, Alpha));
        string destination = _temp.Combine("restored");
        DateTime stamp = new(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        await Assert.ThrowsAsync<ArgumentException>(() => ops.ExtractArchiveAsync(
            archive,
            destination,
            new ExtractionPlan([new ExtractionEntry(Entry("a.txt"), stamp, Alpha.Length), new ExtractionEntry(Entry(ArchivePayload.ManifestEntryName), stamp, Alpha.Length)], []),
            null,
            CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => ops.ExtractArchiveAsync(
            archive,
            destination,
            new ExtractionPlan([], [Entry(".SavegameBunker/sub/")]),
            null,
            CancellationToken.None));

        Assert.False(Directory.Exists(destination));
    }

    [Fact]
    public async Task ExtractArchive_refuses_entries_that_are_equal_under_the_windows_comparer()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string archive = MakeArchive(("a.txt", Alpha), ("A.TXT", Beta));
        DateTime stamp = new(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        ExtractionPlan plan = new([new ExtractionEntry(Entry("a.txt"), stamp, Alpha.Length), new ExtractionEntry(Entry("A.TXT"), stamp, Beta.Length)], []);

        await Assert.ThrowsAsync<ArgumentException>(
            () => ops.ExtractArchiveAsync(archive, _temp.Combine("restored"), plan, null, CancellationToken.None));

        Assert.False(Directory.Exists(_temp.Combine("restored")));
    }

    [Fact]
    public async Task CreateArchive_writes_a_backslash_entry_name_with_forward_slashes()
    {
        // APPNOTE 4.4.17: a ZIP entry name separates folders with '/'. ArchiveEntryPath accepts '\' too.
        PhysicalFileOperations ops = new(TimeProvider.System);
        string source = _temp.Combine("b.bin");
        await File.WriteAllBytesAsync(source, Beta, TestContext.Current.CancellationToken);
        DateTime stamp = new(2023, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        ArchivePayload payload = new(
            [new ArchivePayloadEntry(Entry("dir\\b.bin"), source, stamp)],
            [Entry("empty\\")],
            stamp,
            (_, _) => Encoding.UTF8.GetBytes("{}"));
        string archive = _temp.Combine("slashes.zip");

        await ops.CreateArchiveAsync(archive, payload, null, CancellationToken.None);

        Assert.Equal(
            ["dir/b.bin", "empty/", ArchivePayload.ManifestEntryName],
            ReadEntries(archive).Select(entry => entry.Name));
    }

    [Fact]
    public async Task CreateArchive_writes_an_empty_directory_given_without_a_trailing_separator_as_a_directory_entry()
    {
        // Snapshot holds empty folders as plain names ("empty"); the archive must still record a folder, not a file.
        PhysicalFileOperations ops = new(TimeProvider.System);
        DateTime stamp = new(2023, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        ArchivePayload payload = new([], [Entry("empty"), Entry("dir\\sub")], stamp, (_, _) => Encoding.UTF8.GetBytes("{}"));
        string archive = _temp.Combine("dirs.zip");

        await ops.CreateArchiveAsync(archive, payload, null, CancellationToken.None);

        Assert.Equal(
            ["empty/", "dir/sub/", ArchivePayload.ManifestEntryName],
            ReadEntries(archive).Select(entry => entry.Name));
    }

    [Fact]
    public async Task ExtractArchive_finds_a_backslash_entry_by_its_forward_slash_name_and_refuses_both_spellings_at_once()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        DateTime stamp = new(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        string backslash = MakeArchive(("dir\\b.bin", Beta));
        string both = MakeArchive(("dir\\b.bin", Beta), ("dir/b.bin", Alpha));
        ExtractionPlan plan = new([new ExtractionEntry(Entry("dir/b.bin"), stamp, Beta.Length)], []);

        await ops.ExtractArchiveAsync(backslash, _temp.Combine("r1"), plan, null, CancellationToken.None);
        await Assert.ThrowsAsync<InvalidDataException>(() => ops.ExtractArchiveAsync(
            both, _temp.Combine("r2"), plan, null, CancellationToken.None));

        Assert.Equal(Beta, await File.ReadAllBytesAsync(Path.Combine(_temp.Combine("r1"), "dir", "b.bin"), TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(_temp.Combine("r2")));
    }

    [Fact]
    public async Task ExtractArchive_fails_when_a_planned_entry_is_missing_or_ambiguous_and_creates_nothing()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        DateTime stamp = new(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        string archive = MakeArchive(("a.txt", Alpha));
        string twice = MakeArchive(("a.txt", Alpha), ("a.txt", Beta));

        await Assert.ThrowsAsync<InvalidDataException>(() => ops.ExtractArchiveAsync(
            archive,
            _temp.Combine("r1"),
            new ExtractionPlan([new ExtractionEntry(Entry("b.txt"), stamp, Alpha.Length)], []),
            null,
            CancellationToken.None));
        await Assert.ThrowsAsync<InvalidDataException>(() => ops.ExtractArchiveAsync(
            twice,
            _temp.Combine("r2"),
            new ExtractionPlan([new ExtractionEntry(Entry("a.txt"), stamp, Alpha.Length)], []),
            null,
            CancellationToken.None));

        Assert.False(Directory.Exists(_temp.Combine("r1")));
        Assert.False(Directory.Exists(_temp.Combine("r2")));
    }

    [Fact]
    public async Task ExtractArchive_fails_when_the_destination_exists_and_an_empty_plan_creates_only_the_destination()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string archive = MakeArchive(("a.txt", Alpha));
        string existing = _temp.Combine("existing");
        Directory.CreateDirectory(existing);
        string fresh = _temp.Combine("fresh");

        await Assert.ThrowsAsync<IOException>(
            () => ops.ExtractArchiveAsync(archive, existing, new ExtractionPlan([], []), null, CancellationToken.None));
        await ops.ExtractArchiveAsync(archive, fresh, new ExtractionPlan([], []), null, CancellationToken.None);

        Assert.True(Directory.Exists(fresh));
        Assert.Empty(Directory.EnumerateFileSystemEntries(fresh));
    }

    [Fact]
    public async Task ExtractArchive_stops_on_cancellation()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string archive = MakeArchive(("a.txt", Alpha), ("b.bin", Beta));
        DateTime stamp = new(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        ExtractionPlan plan = new([new ExtractionEntry(Entry("a.txt"), stamp, Alpha.Length), new ExtractionEntry(Entry("b.bin"), stamp, Beta.Length)], []);
        using CancellationTokenSource cts = new();
        CancelingProgress progress = new(cts, afterBytes: Alpha.Length);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ops.ExtractArchiveAsync(archive, _temp.Combine("restored"), plan, progress, cts.Token));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-062")]
    public async Task ExtractArchive_fails_when_an_entry_yields_more_bytes_than_planned_and_never_writes_a_complete_copy()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string archive = MakeArchive(("big.bin", Beta));
        string destination = _temp.Combine("restored");
        DateTime stamp = new(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        ExtractionPlan plan = new([new ExtractionEntry(Entry("big.bin"), stamp, Length: 100)], []);

        await Assert.ThrowsAsync<InvalidDataException>(() => ops.ExtractArchiveAsync(archive, destination, plan, null, CancellationToken.None));

        // At most Length + 1 bytes were written: a deflate bomb with lying sizes cannot fill the disk.
        long written = new FileInfo(Path.Combine(destination, "big.bin")).Length;
        Assert.InRange(written, 0, 101);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-062")]
    public async Task ExtractArchive_stops_a_highly_compressed_entry_at_its_planned_length()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        byte[] zeros = new byte[20_000_000];
        string archive = MakeArchive(("bomb.bin", zeros));
        string destination = _temp.Combine("restored");
        DateTime stamp = new(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        ExtractionPlan plan = new([new ExtractionEntry(Entry("bomb.bin"), stamp, Length: 10)], []);

        await Assert.ThrowsAsync<InvalidDataException>(() => ops.ExtractArchiveAsync(archive, destination, plan, null, CancellationToken.None));

        Assert.Equal(11, new FileInfo(Path.Combine(destination, "bomb.bin")).Length);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-062")]
    public async Task ExtractArchive_fails_when_an_entry_yields_fewer_bytes_than_planned()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string archive = MakeArchive(("a.txt", Alpha));
        DateTime stamp = new(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        ExtractionPlan plan = new([new ExtractionEntry(Entry("a.txt"), stamp, Alpha.Length + 1)], []);

        await Assert.ThrowsAsync<InvalidDataException>(
            () => ops.ExtractArchiveAsync(archive, _temp.Combine("restored"), plan, null, CancellationToken.None));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-062")]
    public async Task ExtractArchive_refuses_a_negative_planned_length_before_any_write()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string archive = MakeArchive(("a.txt", Alpha));
        DateTime stamp = new(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        ExtractionPlan plan = new([new ExtractionEntry(Entry("a.txt"), stamp, -1)], []);

        await Assert.ThrowsAsync<ArgumentException>(
            () => ops.ExtractArchiveAsync(archive, _temp.Combine("restored"), plan, null, CancellationToken.None));

        Assert.False(Directory.Exists(_temp.Combine("restored")));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-062")]
    public async Task ExtractArchive_keeps_the_entrys_own_time_when_the_plan_carries_none()
    {
        PhysicalFileOperations ops = new(TimeProvider.System);
        string source = _temp.Combine("b.bin");
        await File.WriteAllBytesAsync(source, Beta, TestContext.Current.CancellationToken);
        DateTime packed = new(2023, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        ArchivePayload payload = new([new ArchivePayloadEntry(Entry("b.bin"), source, packed)], [], packed, (_, _) => Encoding.UTF8.GetBytes("{}"));
        string archive = _temp.Combine("timed.zip");
        await ops.CreateArchiveAsync(archive, payload, null, CancellationToken.None);
        string destination = _temp.Combine("restored");

        await ops.ExtractArchiveAsync(archive, destination, new ExtractionPlan([new ExtractionEntry(Entry("b.bin"), LastWriteUtc: null, Beta.Length)], []), null, CancellationToken.None);

        // A ZIP entry time has a 2-second floor.
        TimeSpan difference = (File.GetLastWriteTimeUtc(Path.Combine(destination, "b.bin")) - packed).Duration();
        Assert.True(difference <= TimeSpan.FromSeconds(2), $"The extracted time differs by {difference}.");
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-064")]
    public async Task ExtractArchive_reads_an_archive_that_another_process_holds_open_for_writing()
    {
        RequireWindowsLock();
        PhysicalFileOperations ops = new(TimeProvider.System);
        string archive = MakeArchive(("a.txt", Alpha));
        string destination = _temp.Combine("restored");
        DateTime stamp = new(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        using FileStream syncClient = new(archive, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
        await ops.ExtractArchiveAsync(
            archive, destination, new ExtractionPlan([new ExtractionEntry(Entry("a.txt"), stamp, Alpha.Length)], []), null, CancellationToken.None);

        Assert.Equal(Alpha, await File.ReadAllBytesAsync(Path.Combine(destination, "a.txt"), TestContext.Current.CancellationToken));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-064")]
    public async Task ExtractArchive_on_an_exclusively_held_archive_waits_one_retry_delay_then_extracts()
    {
        RequireWindowsLock();
        CountingTimeProvider clock = new();
        PhysicalFileOperations ops = new(clock);
        string archive = MakeArchive(("a.txt", Alpha));
        string destination = _temp.Combine("restored");
        DateTime stamp = new(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        ExtractionPlan plan = new([new ExtractionEntry(Entry("a.txt"), stamp, Alpha.Length)], []);

        FileStream hold = new(archive, FileMode.Open, FileAccess.Read, FileShare.None);
        Task extract = ops.ExtractArchiveAsync(archive, destination, plan, null, CancellationToken.None);
        await WaitForAsync(() => clock.TimersCreated == 1);

        Assert.False(extract.IsCompleted);
        await hold.DisposeAsync();
        clock.Advance(PhysicalFileOperations.RetryDelay);
        await extract;

        Assert.Equal(Alpha, await File.ReadAllBytesAsync(Path.Combine(destination, "a.txt"), TestContext.Current.CancellationToken));
        Assert.Equal(1, clock.TimersCreated);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-064")]
    public async Task An_archive_hold_that_is_never_released_propagates_the_original_IOException_and_creates_no_destination()
    {
        RequireWindowsLock();
        CountingTimeProvider clock = new();
        PhysicalFileOperations ops = new(clock);
        string archive = MakeArchive(("a.txt", Alpha));
        string destination = _temp.Combine("restored");
        DateTime stamp = new(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        ExtractionPlan plan = new([new ExtractionEntry(Entry("a.txt"), stamp, Alpha.Length)], []);

        using FileStream hold = new(archive, FileMode.Open, FileAccess.Read, FileShare.None);
        Task extract = ops.ExtractArchiveAsync(archive, destination, plan, null, CancellationToken.None);
        for (int retry = 1; retry < PhysicalFileOperations.MaxAttempts; retry++)
        {
            await WaitForAsync(() => clock.TimersCreated == retry);
            clock.Advance(PhysicalFileOperations.RetryDelay);
        }

        IOException error = await Assert.ThrowsAsync<IOException>(() => extract);

        Assert.Equal(unchecked((int)0x80070020), error.HResult);
        Assert.Equal(PhysicalFileOperations.MaxAttempts - 1, clock.TimersCreated);
        Assert.False(Directory.Exists(destination));
    }

    // ---- helpers -------------------------------------------------------------------------------

    private static string CreateJunction(string link, string target)
    {
        ProcessStartInfo start = new("cmd.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add("/c");
        start.ArgumentList.Add("mklink");
        start.ArgumentList.Add("/J");
        start.ArgumentList.Add(link);
        start.ArgumentList.Add(target);

        using Process? process = Process.Start(start);
        if (process is null)
        {
            return "could not be created (cmd.exe did not start)";
        }

        process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 && Directory.Exists(link) ? string.Empty : "could not be created (mklink failed)";
    }

    private sealed class CountingTimeProvider : FakeTimeProvider
    {
        private int _timersCreated;

        public int TimersCreated => Volatile.Read(ref _timersCreated);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            // Counted once it is registered: a test that sees the count advances the clock, and a later timer would never fire.
            ITimer timer = base.CreateTimer(callback, state, dueTime, period);
            Interlocked.Increment(ref _timersCreated);
            return timer;
        }
    }

    private sealed class RecordingProgress : IProgress<long>
    {
        public List<long> Values { get; } = [];

        public void Report(long value) => Values.Add(value);
    }

    private sealed class CancelingProgress(CancellationTokenSource source, long afterBytes) : IProgress<long>
    {
        public void Report(long value)
        {
            if (value >= afterBytes)
            {
                source.Cancel();
            }
        }
    }
}
