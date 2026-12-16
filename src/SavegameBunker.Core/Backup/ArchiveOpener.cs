using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// Opens an archive for reading with a bounded retry on a sharing violation (BAK-12): a sync client or a
/// virus scanner often holds a just-written archive for a moment, so the open waits
/// <see cref="PhysicalFileOperations.RetryDelay"/> on the injected clock and tries again, up to
/// <see cref="PhysicalFileOperations.MaxAttempts"/> times, about a second in all (T-04-12).
/// </summary>
/// <remarks>
/// Archives only, never a live save file (RESEARCH F13): a game that holds a save open can hold it for
/// minutes, so the hasher opens each of those once and records the failure. Only a sharing or lock
/// violation is retried, through <see cref="UnreadableClassifier.IsTransientLock"/>; every other failure is
/// attempted once and maps to the same code every time, so a refusal is never a coin toss. Cancelling
/// during a delay throws <see cref="OperationCanceledException"/>; no I/O failure throws.
/// </remarks>
internal static class ArchiveOpener
{
    /// <summary>Opens <paramref name="path"/> through <paramref name="ops"/>; the caller owns the stream of a successful result.</summary>
    public static async Task<Result<Stream>> OpenAsync(IFileOperations ops, TimeProvider clock, string path, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(ops);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(path);

        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return Result.Ok(await ops.OpenSharedReadAsync(path, ct).ConfigureAwait(false));
            }
            catch (Exception ex) when (attempt < PhysicalFileOperations.MaxAttempts && UnreadableClassifier.IsTransientLock(ex))
            {
                await Task.Delay(PhysicalFileOperations.RetryDelay, clock, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                return Result.Fail<Stream>(ToError(path, ex));
            }
        }
    }

    /// <summary>
    /// Whether <paramref name="exception"/> says the file is not a readable ZIP: a structure that is wrong
    /// (<see cref="InvalidDataException"/>), cut short (<see cref="EndOfStreamException"/>, which is an
    /// <see cref="IOException"/> and so must be tested before any I/O filter) or a method this build cannot
    /// read (<see cref="NotSupportedException"/>). The manifest reader and the verifier share it, so one
    /// damaged archive is <see cref="ErrorCode.ArchiveCorrupt"/> on both paths and never "could not be opened".
    /// </summary>
    public static bool IsDamagedZip(Exception exception) =>
        exception is InvalidDataException or EndOfStreamException or NotSupportedException;

    /// <summary>
    /// The error an archive read failure maps to: missing, locked, offline cloud, or unreadable for any
    /// other reason, so the same exception is never reported two ways.
    /// </summary>
    public static OperationError ToError(string path, Exception exception)
    {
        ErrorCode code = exception is FileNotFoundException or DirectoryNotFoundException
            ? ErrorCode.ArchiveNotFound
            : UnreadableClassifier.Classify(exception) switch
            {
                UnreadableReason.SharingViolation => ErrorCode.ArchiveLocked,
                UnreadableReason.CloudUnavailable => ErrorCode.ArchiveCloudUnavailable,
                _ => ErrorCode.ArchiveUnreadable,
            };
        return OperationError.Of(code, path).WithDetail(exception.Message);
    }
}
