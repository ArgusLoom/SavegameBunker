namespace SavegameBunker.Core.Backup;

/// <summary>Maps a read failure to the reason the user is told (BAK-12).</summary>
internal static class UnreadableClassifier
{
    public static UnreadableReason Classify(Exception exception) => UnreadableReason.Other;

    public static bool IsTransientLock(Exception exception) => false;
}
