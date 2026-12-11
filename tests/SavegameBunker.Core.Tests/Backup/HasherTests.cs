using System.Security.Cryptography;
using System.Text;
using SavegameBunker.Acceptance.World;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Tests.IO;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// <see cref="Hasher"/>: fills SHA-256 hashes through the shared-read seam, reports cumulative bytes,
/// stops at the first expected-hash mismatch and never retries a live save file (F13, T-04-09).
/// </summary>
public sealed class HasherTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly PhysicalFileOperations _physical = new(TimeProvider.System);

    public void Dispose() => _temp.Dispose();

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-231")]
    public async Task Fill_hashes_every_file_as_lowercase_hex_of_its_SHA256()
    {
        Snapshot snapshot = Walk(("a.dat", "alpha"), ("sub/b.dat", "beta"));

        HashResult result = await new Hasher(_physical).FillAsync(snapshot, null, null, null, CancellationToken.None);

        Assert.False(result.Mismatch);
        Assert.Empty(result.Unreadable);
        Snapshot filled = Assert.IsType<Snapshot>(result.Filled);
        Assert.Equal(Sha256Of("alpha"), filled.Files.Single(f => f.RelativePath == "a.dat").Sha256Hex);
        Assert.Equal(Sha256Of("beta"), filled.Files.Single(f => f.RelativePath == "sub/b.dat").Sha256Hex);
        Assert.All(filled.Files, f => Assert.Matches("^[0-9a-f]{64}$", f.Sha256Hex!));
        Assert.Equal(snapshot.Root, filled.Root);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-232")]
    public async Task Fill_with_an_only_subset_hashes_just_those_paths_and_leaves_the_rest_null()
    {
        Snapshot snapshot = Walk(("a.dat", "alpha"), ("b.dat", "beta"));

        HashResult result = await new Hasher(_physical).FillAsync(snapshot, ["B.DAT"], null, null, CancellationToken.None);

        Snapshot filled = Assert.IsType<Snapshot>(result.Filled);
        Assert.Null(filled.Files.Single(f => f.RelativePath == "a.dat").Sha256Hex);
        Assert.Equal(Sha256Of("beta"), filled.Files.Single(f => f.RelativePath == "b.dat").Sha256Hex);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-233")]
    public async Task Fill_stops_at_the_first_hash_that_differs_without_reading_the_remaining_files()
    {
        Snapshot snapshot = Walk(("a.dat", "alpha"), ("b.dat", "beta"), ("c.dat", "gamma"));
        Dictionary<string, string> expected = new(WindowsPathComparer.Instance)
        {
            ["a.dat"] = Sha256Of("alpha"),
            ["b.dat"] = Sha256Of("not beta"),
            ["c.dat"] = Sha256Of("gamma"),
        };
        ReadObserver observer = new(_physical);

        HashResult result = await new Hasher(observer).FillAsync(snapshot, null, expected, null, CancellationToken.None);

        Assert.True(result.Mismatch);
        Assert.Null(result.Filled);
        Assert.Equal(2, observer.Opens.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-233")]
    public async Task Fill_with_every_expected_hash_matching_returns_the_filled_snapshot()
    {
        Snapshot snapshot = Walk(("a.dat", "alpha"), ("b.dat", "beta"));
        Dictionary<string, string> expected = new(WindowsPathComparer.Instance)
        {
            ["A.dat"] = Sha256Of("alpha"),
            ["b.dat"] = Sha256Of("beta"),
        };

        HashResult result = await new Hasher(_physical).FillAsync(snapshot, null, expected, null, CancellationToken.None);

        Assert.False(result.Mismatch);
        Assert.NotNull(result.Filled);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-234")]
    public async Task A_file_that_fails_to_open_is_recorded_with_its_classified_reason_and_opened_once()
    {
        Snapshot snapshot = Walk(("a.dat", "alpha"), ("locked.dat", "beta"));
        ReadObserver observer = new(_physical)
        {
            FailOn = "locked.dat",
            Failure = () => new IOException("held", unchecked((int)0x80070020)),
        };

        HashResult result = await new Hasher(observer).FillAsync(snapshot, null, null, null, CancellationToken.None);

        Assert.Null(result.Filled);
        Assert.False(result.Mismatch);
        UnreadablePath unreadable = Assert.Single(result.Unreadable);
        Assert.Equal("locked.dat", unreadable.RelativePath);
        Assert.Equal(UnreadableReason.SharingViolation, unreadable.Reason);
        Assert.Equal(1, observer.Opens.Count(path => Path.GetFileName(path) == "locked.dat"));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-235")]
    public async Task Progress_is_cumulative_monotonic_and_ends_at_the_sum_of_the_hashed_lengths()
    {
        string big = new('x', 200_000);
        Snapshot snapshot = Walk(("a.dat", big), ("b.dat", "small"));
        RecordingProgress<long> progress = new();

        await new Hasher(_physical).FillAsync(snapshot, null, null, progress, CancellationToken.None);

        IReadOnlyList<long> reports = progress.Values;
        Assert.True(reports.Count >= 3, "a 200,000 byte file takes more than one read");
        Assert.True(reports.SequenceEqual(reports.Order()), "reports must not decrease");
        Assert.Equal(big.Length + "small".Length, reports[^1]);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-236")]
    public async Task A_cancelled_token_stops_the_fill_with_OperationCanceledException_and_leaves_no_stream_open()
    {
        Snapshot snapshot = Walk(("a.dat", "alpha"), ("b.dat", "beta"));
        using CancellationTokenSource source = new();
        ReadObserver observer = new(_physical) { CancelOnOpen = (2, source) };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new Hasher(observer).FillAsync(snapshot, null, null, null, source.Token));

        Assert.Equal(0, observer.OpenStreams);
    }

    private Snapshot Walk(params (string Path, string Content)[] files)
    {
        string root = _temp.Combine("saves");
        Directory.CreateDirectory(root);
        foreach ((string path, string content) in files)
        {
            string full = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, content);
        }

        return SnapshotWalker.Walk(root, CancellationToken.None).Snapshot;
    }

    private static string Sha256Of(string content) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content)));

    /// <summary>Delegates reads to the real seam, counts opens and open streams, and can fail or cancel on demand.</summary>
    private sealed class ReadObserver(IFileOperations inner) : IFileOperations
    {
        private int _openStreams;

        public List<string> Opens { get; } = [];

        public int OpenStreams => Volatile.Read(ref _openStreams);

        public string? FailOn { get; init; }

        public Func<Exception>? Failure { get; init; }

        public (int Opens, CancellationTokenSource Source)? CancelOnOpen { get; init; }

        public async ValueTask<Stream> OpenSharedReadAsync(string path, CancellationToken cancellationToken)
        {
            Opens.Add(path);
            if (FailOn is not null && Path.GetFileName(path) == FailOn)
            {
                throw Failure!();
            }

            if (CancelOnOpen is { } cancel && Opens.Count == cancel.Opens)
            {
                await cancel.Source.CancelAsync();
            }

            Stream stream = await inner.OpenSharedReadAsync(path, cancellationToken);
            Interlocked.Increment(ref _openStreams);
            return new TrackedStream(stream, () => Interlocked.Decrement(ref _openStreams));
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

        public Task CopyNewAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task AppendLineAsync(string path, string line, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    /// <summary>Forwards reads and reports when it is disposed, so a test can prove no stream is left open.</summary>
    private sealed class TrackedStream(Stream inner, Action onDispose) : Stream
    {
        private bool _disposed;

        public override bool CanRead => inner.CanRead;

        public override bool CanSeek => inner.CanSeek;

        public override bool CanWrite => false;

        public override long Length => inner.Length;

        public override long Position
        {
            get => inner.Position;
            set => inner.Position = value;
        }

        public override void Flush() => inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            inner.ReadAsync(buffer, cancellationToken);

        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                _disposed = true;
                inner.Dispose();
                onDispose();
            }

            base.Dispose(disposing);
        }
    }
}

/// <summary>
/// <see cref="FreeSpace"/>: a display-only figure that gives up quietly and creates nothing, whatever
/// the volume (BHV-BACKUP-115 to 120 hold the same rules through the driver).
/// </summary>
public sealed class FreeSpaceTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-237")]
    public void A_fully_qualified_local_path_gives_a_positive_figure_and_a_missing_folder_is_not_created()
    {
        string missing = _temp.Combine("never-created", "deeper");

        long? free = FreeSpace.TryGet(missing);

        Assert.True(free > 0);
        Assert.False(Directory.Exists(_temp.Combine("never-created")));
    }

    [Theory]
    [Trait("Behavior", "BHV-BACKUP-237")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-drive-path")]
    [InlineData(@"relative\backups")]
    [InlineData(@"\\nonexistent-server\share\backups")]
    public void Empty_whitespace_relative_and_UNC_input_gives_no_value(string? path)
    {
        Assert.Null(FreeSpace.TryGet(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-237")]
    public void An_unmounted_drive_letter_gives_no_value()
    {
        HashSet<char> mounted = DriveInfo.GetDrives().Select(drive => char.ToUpperInvariant(drive.Name[0])).ToHashSet();
        char unmounted = Enumerable.Range('A', 26).Select(c => (char)c).FirstOrDefault(letter => !mounted.Contains(letter));
        Assert.True(unmounted != default, "all 26 drive letters are mounted");

        Assert.Null(FreeSpace.TryGet($"{unmounted}:\\backups"));
    }
}
