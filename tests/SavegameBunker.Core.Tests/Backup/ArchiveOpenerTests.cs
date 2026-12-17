using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Tests.Catalog;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// <see cref="ArchiveOpener"/>: an archive open retries a sharing violation a bounded number of times on
/// the injected clock and nothing else (BAK-12, T-04-12). Attempts are counted by the double itself, so a
/// retry that is missing or too generous shows as a number, not as a timing.
/// </summary>
public sealed class ArchiveOpenerTests
{
    private const string ArchivePath = "backups/slot-game/2026-12-08_100341.zip";

    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-246")]
    public async Task A_sharing_violation_is_retried_after_RetryDelay_on_the_injected_clock_until_the_holder_lets_go()
    {
        FakeTimeProvider clock = new();
        ScriptedOpen ops = new([Locked(0x80070020), Locked(0x80070020)]);

        Task<Result<Stream>> task = ArchiveOpener.OpenAsync(ops, clock, ArchivePath, Ct);

        await WaitUntilAsync(() => ops.Attempts == 1);
        clock.Advance(PhysicalFileOperations.RetryDelay - TimeSpan.FromMilliseconds(1));
        await Task.Delay(50, Ct);
        Assert.Equal(1, ops.Attempts);
        Assert.False(task.IsCompleted);

        clock.Advance(TimeSpan.FromMilliseconds(1));
        await WaitUntilAsync(() => ops.Attempts == 2);
        clock.Advance(PhysicalFileOperations.RetryDelay);

        Result<Stream> result = await task;

        Assert.True(result.IsSuccess);
        Assert.Equal(3, ops.Attempts);
        await result.Value!.DisposeAsync();
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-247")]
    public async Task A_holder_that_never_lets_go_gives_ArchiveLocked_after_exactly_MaxAttempts()
    {
        FakeTimeProvider clock = new();
        ScriptedOpen ops = new([], always: () => Locked(0x80070021));

        Task<Result<Stream>> task = ArchiveOpener.OpenAsync(ops, clock, ArchivePath, Ct);
        await CatalogWorld.AdvanceUntilCompletedAsync(clock, task, Ct);
        Result<Stream> result = await task;

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ArchiveLocked, result.Error!.Code);
        Assert.Equal([ArchivePath], result.Error.Arguments);
        Assert.Equal(PhysicalFileOperations.MaxAttempts, ops.Attempts);
    }

    public static TheoryData<string, ErrorCode> NonTransientFailures => new()
    {
        { "denied", ErrorCode.ArchiveUnreadable },
        { "io", ErrorCode.ArchiveUnreadable },
        { "missing-file", ErrorCode.ArchiveNotFound },
        { "missing-folder", ErrorCode.ArchiveNotFound },
        { "cloud", ErrorCode.ArchiveCloudUnavailable },
    };

    [Theory]
    [MemberData(nameof(NonTransientFailures))]
    [Trait("Behavior", "BHV-BACKUP-248")]
    public async Task A_non_transient_failure_is_attempted_once_and_maps_to_the_same_code_on_every_call(string failure, ErrorCode expected)
    {
        FakeTimeProvider clock = new();
        ScriptedOpen ops = new([], always: () => Make(failure));

        Result<Stream> first = await ArchiveOpener.OpenAsync(ops, clock, ArchivePath, Ct);
        Result<Stream> second = await ArchiveOpener.OpenAsync(ops, clock, ArchivePath, Ct);

        Assert.Equal(expected, first.Error?.Code);
        Assert.Equal(expected, second.Error?.Code);
        Assert.Equal([ArchivePath], first.Error!.Arguments);
        Assert.Equal(2, ops.Attempts);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-249")]
    public async Task An_offline_cloud_provider_is_reported_differently_from_a_lock_and_is_not_retried()
    {
        FakeTimeProvider clock = new();
        ScriptedOpen cloud = new([], always: () => Make("cloud"));
        ScriptedOpen locked = new([], always: () => Locked(0x80070020));

        Result<Stream> offline = await ArchiveOpener.OpenAsync(cloud, clock, ArchivePath, Ct);
        Task<Result<Stream>> held = ArchiveOpener.OpenAsync(locked, clock, ArchivePath, Ct);
        await CatalogWorld.AdvanceUntilCompletedAsync(clock, held, Ct);

        Assert.Equal(ErrorCode.ArchiveCloudUnavailable, offline.Error!.Code);
        Assert.Equal(1, cloud.Attempts);
        Assert.Equal(ErrorCode.ArchiveLocked, (await held).Error!.Code);
        Assert.NotEqual(offline.Error.Code, (await held).Error!.Code);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-250")]
    public async Task A_cancel_during_the_retry_delay_throws_OperationCanceledException()
    {
        FakeTimeProvider clock = new();
        ScriptedOpen ops = new([], always: () => Locked(0x80070020));
        using CancellationTokenSource source = new();

        Task<Result<Stream>> task = ArchiveOpener.OpenAsync(ops, clock, ArchivePath, source.Token);
        await WaitUntilAsync(() => ops.Attempts == 1);
        Assert.False(task.IsCompleted);
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.Equal(1, ops.Attempts);
    }

    [Theory]
    [InlineData(typeof(InvalidDataException), true)]
    [InlineData(typeof(EndOfStreamException), true)]
    [InlineData(typeof(NotSupportedException), true)]
    [InlineData(typeof(IOException), false)]
    [InlineData(typeof(UnauthorizedAccessException), false)]
    [InlineData(typeof(FileNotFoundException), false)]
    [Trait("Behavior", "BHV-BACKUP-337")]
    public void A_truncated_or_unreadable_ZIP_structure_is_one_set_of_exceptions_for_the_manifest_reader_and_the_verifier(Type exception, bool damaged)
    {
        Exception ex = (Exception)Activator.CreateInstance(exception, "x")!;

        Assert.Equal(damaged, ArchiveOpener.IsDamagedZip(ex));
    }

    private static IOException Locked(uint hresult) => new("held", unchecked((int)hresult));

    private static Exception Make(string failure) => failure switch
    {
        "denied" => new UnauthorizedAccessException("denied"),
        "io" => new IOException("something else"),
        "missing-file" => new FileNotFoundException("gone"),
        "missing-folder" => new DirectoryNotFoundException("gone"),
        "cloud" => new IOException("cloud", unchecked((int)0x8007016A)),
        _ => throw new ArgumentOutOfRangeException(nameof(failure)),
    };

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(15);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "the condition did not become true");
            await Task.Delay(5, Ct);
        }
    }

    /// <summary>Fails the scripted opens in order, then every open (or none) the way <c>always</c> says; counts every attempt.</summary>
    private sealed class ScriptedOpen(IReadOnlyList<Exception> script, Func<Exception>? always = null) : IFileOperations
    {
        private int _attempts;

        public int Attempts => Volatile.Read(ref _attempts);

        public ValueTask<Stream> OpenSharedReadAsync(string path, CancellationToken cancellationToken)
        {
            int attempt = Interlocked.Increment(ref _attempts);
            if (attempt <= script.Count)
            {
                throw script[attempt - 1];
            }

            if (always is not null)
            {
                throw always();
            }

            return new ValueTask<Stream>(new MemoryStream([1, 2, 3]));
        }

        public Task CreateDirectoryAsync(string path, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task WriteNewAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task WriteDurableAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task ReplaceFileAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task PublishNewAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task MoveDirectoryAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task DeleteFileAsync(string path, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task DeleteDirectoryAsync(string path, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task CreateArchiveAsync(string stagingPath, ArchivePayload payload, IProgress<long>? progress, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task ExtractArchiveAsync(string archivePath, string destinationDirectory, ExtractionPlan plan, IProgress<long>? progress, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task CopyNewAsync(string sourcePath, string targetPath, IProgress<long>? progress, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task AppendLineAsync(string path, string line, CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
