namespace SavegameBunker.Core.Backup;

/// <summary>
/// The size beyond which a save set is flagged as unusually large (BHV-STATUS-026). The limits equal
/// v1's, so a game flagged in v1 is flagged in v2.
/// </summary>
public static class SaveSetLimits
{
    /// <summary>More files than this flag the save set.</summary>
    public const long MaxFiles = 20_000;

    /// <summary>More bytes than this (5 GiB) flag the save set.</summary>
    public const long MaxBytes = 5L * 1024 * 1024 * 1024;

    /// <summary>True when either count is strictly above its limit; a set exactly at a limit is not flagged.</summary>
    /// <param name="fileCount">How many files the save set holds.</param>
    /// <param name="totalBytes">Their combined size.</param>
    public static bool IsOversized(long fileCount, long totalBytes) =>
        throw new NotImplementedException("SaveSetLimits.IsOversized is implemented in the GREEN step");
}
