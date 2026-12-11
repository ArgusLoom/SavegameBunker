using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Backup;

/// <summary>Opens an archive for reading (scaffold: one attempt, no classification yet).</summary>
internal static class ArchiveOpener
{
    public static async Task<Result<Stream>> OpenAsync(IFileOperations ops, TimeProvider clock, string path, CancellationToken ct)
    {
        try
        {
            return Result.Ok(await ops.OpenSharedReadAsync(path, ct).ConfigureAwait(false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Result.Fail<Stream>(OperationError.Of(ErrorCode.ArchiveUnreadable, path));
        }
    }
}
