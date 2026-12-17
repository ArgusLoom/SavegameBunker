namespace SavegameBunker.Core.IO;

/// <summary>
/// Marks an <see cref="IFileOperations"/> member that changes disk state. The fault-injection wrapper
/// of the test suite gives each such call one index, so a crash can be injected after every call
/// (CONT-08).
/// </summary>
/// <remarks>
/// Not named ReadOnly, to avoid <c>System.ComponentModel.ReadOnlyAttribute</c>. A reflection test
/// requires every member of the interface to carry exactly one of the two markers.
/// </remarks>
[AttributeUsage(AttributeTargets.Method)]
public sealed class MutatingAttribute : Attribute
{
}

/// <summary>
/// Marks an <see cref="IFileOperations"/> member that reads only and never takes a call index.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class NonMutatingAttribute : Attribute
{
}

/// <summary>
/// The single seam through which Core and App change the filesystem (CONT-08, ARCH-04): every
/// mutation of phases 3 to 8 is one of the members below, and the banned-API lists forbid the
/// underlying BCL calls everywhere except <c>PhysicalFileOperations</c>.
/// </summary>
/// <remarks>
/// One call is one counted index: a retry inside <c>PhysicalFileOperations</c> and every entry written
/// by <see cref="CreateArchiveAsync"/> stay inside that one call, so a crash test can kill the process
/// after each call and see what a killed process would leave. The file logger receives the unwrapped
/// instance, so log appends never shift an index (ARCHITECTURE 4.4).
///
/// Every member is asynchronous, because the bounded retry needs a delay on the injected
/// <see cref="TimeProvider"/> and the archive members take a token and report progress.
///
/// Errors surface as BCL exceptions (<see cref="IOException"/>, <see cref="UnauthorizedAccessException"/>,
/// <see cref="InvalidDataException"/>, <see cref="OperationCanceledException"/>); each service maps them
/// to its own outcome, because only the service knows what the failure means for its operation.
/// </remarks>
public interface IFileOperations
{
    /// <summary>Creates <paramref name="path"/> and any missing parent folders. Succeeds when the folder exists.</summary>
    [Mutating]
    Task CreateDirectoryAsync(string path, CancellationToken cancellationToken);

    /// <summary>
    /// Creates <paramref name="path"/> holding <paramref name="content"/>. Fails when the file exists,
    /// so a hand-edited file is never overwritten; the parent folder must exist.
    /// </summary>
    [Mutating]
    Task WriteNewAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

    /// <summary>Creates or truncates <paramref name="path"/>, writes <paramref name="content"/> and flushes it to disk.</summary>
    [Mutating]
    Task WriteDurableAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

    /// <summary>Replaces <paramref name="targetPath"/> with <paramref name="sourcePath"/> without keeping a backup file.</summary>
    [Mutating]
    Task ReplaceFileAsync(string sourcePath, string targetPath, CancellationToken cancellationToken);

    /// <summary>
    /// Moves a file and fails when <paramref name="targetPath"/> exists. Retries a bounded number of times on a sharing
    /// violation only; an existing target is not one and fails at once.
    /// </summary>
    [Mutating]
    Task PublishNewAsync(string sourcePath, string targetPath, CancellationToken cancellationToken);

    /// <summary>
    /// Moves a folder. Retries a bounded number of times on a sharing violation only; fails when
    /// <paramref name="targetPath"/> exists.
    /// </summary>
    [Mutating]
    Task MoveDirectoryAsync(string sourcePath, string targetPath, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes a file. Succeeds when it is missing and clears a read-only attribute first (a staging copy of a read-only
    /// archive carries the flag) and puts it back when the delete then fails; retries a bounded number of times on a
    /// sharing violation only.
    /// </summary>
    [Mutating]
    Task DeleteFileAsync(string path, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes a folder tree. Succeeds when it is missing. A link inside the tree is deleted as a link
    /// and never followed; a reparse-flagged folder that is not a link (a cloud placeholder) is content and is
    /// deleted with what it holds; read-only attributes are cleared.
    /// </summary>
    [Mutating]
    Task DeleteDirectoryAsync(string path, CancellationToken cancellationToken);

    /// <summary>
    /// Writes the archive at <paramref name="stagingPath"/> (which must not exist) from
    /// <paramref name="payload"/> as one call. Progress reports the bytes packed so far.
    /// </summary>
    [Mutating]
    Task CreateArchiveAsync(string stagingPath, ArchivePayload payload, IProgress<long>? progress, CancellationToken cancellationToken);

    /// <summary>
    /// Extracts exactly the entries of <paramref name="plan"/> from the archive into
    /// <paramref name="destinationDirectory"/> (which must not exist) as one call. Progress reports the
    /// bytes written so far. Each entry is written only up to its expected <see cref="ExtractionEntry.Length"/> and fails
    /// with <see cref="InvalidDataException"/> when it yields more or fewer bytes; every file is flushed to disk before it
    /// is closed (one flush per file; folders are not flushed); the archive is opened with the shared-read rule and a
    /// transient lock is retried like any other lock-tolerant call.
    /// </summary>
    [Mutating]
    Task ExtractArchiveAsync(string archivePath, string destinationDirectory, ExtractionPlan plan, IProgress<long>? progress, CancellationToken cancellationToken);

    /// <summary>
    /// Copies a file and fails when <paramref name="targetPath"/> exists. Cancelling stops the copy part-way and leaves the
    /// partly written target for the caller to delete. A sharing violation on opening the source is retried like a move.
    /// Progress reports the bytes written so far; the target is flushed to disk before the call returns.
    /// </summary>
    [Mutating]
    Task CopyNewAsync(string sourcePath, string targetPath, IProgress<long>? progress, CancellationToken cancellationToken);

    /// <summary>Appends <paramref name="line"/> and a line break to <paramref name="path"/>, creating the file when it is missing.</summary>
    [Mutating]
    Task AppendLineAsync(string path, string line, CancellationToken cancellationToken);

    /// <summary>
    /// Opens a file for reading while a game or another process may still hold it open for writing or
    /// deleting. The one uncounted member: reading changes nothing a crash could leave behind.
    /// </summary>
    [NonMutating]
    ValueTask<Stream> OpenSharedReadAsync(string path, CancellationToken cancellationToken);
}
