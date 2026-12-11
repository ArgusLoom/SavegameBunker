using SavegameBunker.Core.IO;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// Maps a read failure to the reason the user is told, so an offline cloud file is reported differently
/// from a locked one and from a denied one (BAK-12): the right reaction differs for each, and an
/// unrecognised failure is still partial, never empty.
/// </summary>
internal static class UnreadableClassifier
{
    /// <summary>
    /// ERROR_CLOUD_FILE_UNAVAILABLE, the one HRESULT known to mean "a OneDrive placeholder whose content is
    /// not on this PC" from a community source (RESEARCH F13). Assumption A3 of phase 4: the other
    /// ERROR_CLOUD_FILE_* values stay <see cref="UnreadableReason.Other"/> until an observation on a machine
    /// with an offline sync client confirms them (manual check in 04-VALIDATION.md).
    /// </summary>
    private const int CloudFileUnavailable = unchecked((int)0x8007016A);

    /// <summary>The reason for <paramref name="exception"/>; anything unrecognised is <see cref="UnreadableReason.Other"/>.</summary>
    public static UnreadableReason Classify(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (exception is UnauthorizedAccessException)
        {
            return UnreadableReason.AccessDenied;
        }

        if (IsTransientLock(exception))
        {
            return UnreadableReason.SharingViolation;
        }

        return exception is IOException && exception.HResult == CloudFileUnavailable
            ? UnreadableReason.CloudUnavailable
            : UnreadableReason.Other;
    }

    /// <summary>
    /// True for a sharing or lock violation, the only failure worth retrying a bounded number of times. It
    /// reuses the set <c>PhysicalFileOperations</c> retries on, so the two cannot drift apart.
    /// </summary>
    public static bool IsTransientLock(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception is IOException && PhysicalFileOperations.TransientLockHResults.Contains(exception.HResult);
    }
}
