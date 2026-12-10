using System.Text;

namespace SavegameBunker.Core.IO;

/// <summary>
/// The real <see cref="IFileOperations"/>: the one Core file that may call the filesystem and ZIP
/// mutation APIs the ban lists forbid everywhere else (ARCH-04). Its RS0030 exemption in
/// <c>src/.editorconfig</c> is scoped to exactly this file and pinned by an allowlist test.
/// </summary>
/// <remarks>
/// Members that wrap a synchronous BCL call run it on the thread pool through <c>Task.Run</c>, the
/// honest wrapper for an API without an async form. Every error surfaces as the BCL exception; the
/// service that called knows what it means (see <see cref="IFileOperations"/>).
/// </remarks>
public sealed class PhysicalFileOperations : IFileOperations
{
    /// <summary>
    /// How often a lock-tolerant call (move, delete) tries before the original exception propagates.
    /// One logical call stays one counted index however many attempts it takes.
    /// </summary>
    internal const int MaxAttempts = 5;

    /// <summary>The pause between two attempts, on the injected <see cref="TimeProvider"/>.</summary>
    internal static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(200);

    private const int BufferSize = 81920;

    // \r\n always, never Environment.NewLine: a log reads the same on every host.
    private const string LineBreak = "\r\n";

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private readonly TimeProvider _timeProvider;

    /// <summary>Creates the implementation; <paramref name="timeProvider"/> drives the retry delay of the lock-tolerant members.</summary>
    public PhysicalFileOperations(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public Task CreateDirectoryAsync(string path, CancellationToken cancellationToken) =>
        Task.Run(() => Directory.CreateDirectory(path), cancellationToken);

    /// <inheritdoc />
    public async Task WriteNewAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous);
        await using (stream.ConfigureAwait(false))
        {
            await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task WriteDurableAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
    {
        FileStream stream = new(path, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, FileOptions.Asynchronous);
        await using (stream.ConfigureAwait(false))
        {
            await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            await Task.Run(() => stream.Flush(flushToDisk: true), cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public Task ReplaceFileAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
        Task.Run(() => File.Replace(sourcePath, targetPath, destinationBackupFileName: null), cancellationToken);

    /// <inheritdoc />
    public Task PublishNewAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
        Task.Run(() => File.Move(sourcePath, targetPath, overwrite: false), cancellationToken);

    /// <inheritdoc />
    public Task CopyNewAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
        Task.Run(() => File.Copy(sourcePath, targetPath, overwrite: false), cancellationToken);

    /// <inheritdoc />
    public async Task AppendLineAsync(string path, string line, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(line);
        byte[] bytes = Utf8NoBom.GetBytes(line + LineBreak);
        FileStream stream = new(path, FileMode.Append, FileAccess.Write, FileShare.Read, BufferSize, FileOptions.Asynchronous);
        await using (stream.ConfigureAwait(false))
        {
            await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public Task DeleteFileAsync(string path, CancellationToken cancellationToken) =>
        Task.Run(
            () =>
            {
                try
                {
                    File.Delete(path);
                }
                catch (DirectoryNotFoundException)
                {
                    // File.Delete reports a missing parent folder, but the file is missing too, which is success.
                }
            },
            cancellationToken);

    /// <inheritdoc />
    public Task MoveDirectoryAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
        throw new NotSupportedException("MoveDirectoryAsync arrives in Task 2 of plan 02-08." + _timeProvider.GetType().Name);

    /// <inheritdoc />
    public Task DeleteDirectoryAsync(string path, CancellationToken cancellationToken) =>
        throw new NotSupportedException("DeleteDirectoryAsync arrives in Task 2 of plan 02-08.");

    /// <inheritdoc />
    public Task CreateArchiveAsync(string stagingPath, ArchivePayload payload, IProgress<long>? progress, CancellationToken cancellationToken) =>
        throw new NotSupportedException("CreateArchiveAsync arrives in Task 2 of plan 02-08.");

    /// <inheritdoc />
    public Task ExtractArchiveAsync(string archivePath, string destinationDirectory, ExtractionPlan plan, IProgress<long>? progress, CancellationToken cancellationToken) =>
        throw new NotSupportedException("ExtractArchiveAsync arrives in Task 2 of plan 02-08.");

    /// <inheritdoc />
    public ValueTask<Stream> OpenSharedReadAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // FileShare.ReadWrite | FileShare.Delete: a game may still hold the file open for writing, and
        // v1's FileShare.Read refused such a file. The rule lives here, in one file (CONT-08).
        FileStream stream = new(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        return new ValueTask<Stream>(stream);
    }
}
