using System.Diagnostics.CodeAnalysis;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Catalog;

/// <summary>
/// One open catalog: what was last loaded, and the bytes it came from. The session is the unit the
/// writer rules name: a save goes ahead only when the file still holds the bytes this session last
/// loaded or wrote (D-01), and its first write keeps a safety copy (D-03).
/// </summary>
/// <remarks>
/// The catalog path is resolved once per load (CAT-05), so a symlinked catalog is read and written at
/// its target and the link stays a link. Loads and saves on one session are serialized by an
/// instance gate; v1's process-wide static gate is not carried over.
/// </remarks>
[SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "The gate never exposes its wait handle, so it holds no unmanaged resource to release.")]
public sealed class CatalogSession
{
    // Windows error codes (low word of IOException.HResult) that mean the folder's network location
    // cannot be reached: ERROR_BAD_NETPATH, ERROR_BAD_NET_NAME, ERROR_NETWORK_UNREACHABLE.
    private static readonly HashSet<int> NetworkUnavailableCodes = [53, 67, 1231];

    private readonly CatalogService _service;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private byte[]? _baseline;

    internal CatalogSession(CatalogService service, string path)
    {
        _service = service;
        Path = path;
        Current = CatalogLoad.FatalLoad(path, OperationError.Of(ErrorCode.CatalogUnreadable, path));
    }

    /// <summary>The catalog path as given; messages name the file the way the user named it.</summary>
    public string Path { get; }

    /// <summary>The catalog path after link resolution, where every read and write happens (CAT-05); null when it did not resolve.</summary>
    internal string? ResolvedPath { get; private set; }

    /// <summary>What the last load or write produced.</summary>
    public CatalogLoad Current { get; private set; }

    /// <summary>
    /// Reads the catalog again, as the Refresh command does and as a refused save does (D-02). An absent
    /// file is seeded again (CAT-01); a malformed one is reported and left alone (D-07).
    /// </summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    public async Task<CatalogLoad> ReloadAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await LoadCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Loads or seeds the catalog and replaces <see cref="Current"/> and the baseline. Caller holds the gate.</summary>
    private async Task<CatalogLoad> LoadCoreAsync(CancellationToken cancellationToken)
    {
        _baseline = null;
        ResolvedPath = null;

        string full;
        try
        {
            full = System.IO.Path.GetFullPath(Path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return SetFatal(ErrorCode.CatalogUnreadable, ex.Message);
        }

        var canonicalizer = _service.Canonicalizer;
        var resolved = await Task.Run(() => canonicalizer.Canonicalize(full), cancellationToken).ConfigureAwait(false);
        if (resolved is null)
        {
            // Fail closed: a path that cannot be resolved could point anywhere (CAT-05).
            return SetFatal(ErrorCode.CatalogUnreadable, "The catalog path could not be resolved.");
        }

        if (Directory.Exists(resolved))
        {
            return SetFatal(ErrorCode.CatalogUnreadable, "A folder is where the catalog file belongs.");
        }

        var folder = System.IO.Path.GetDirectoryName(resolved);
        var catalogDirectory = System.IO.Path.GetDirectoryName(full);

        // Two passes at most: a file that vanishes between the existence check and the read is seeded on
        // the second pass, and a seed that loses the race to another writer reads that writer's file.
        for (var pass = 0; pass < 2; pass++)
        {
            if (!File.Exists(resolved))
            {
                if (folder is null || !Directory.Exists(folder))
                {
                    // CAT-02: never create the folder and never substitute another catalog.
                    return SetFatal(ErrorCode.CatalogFolderUnavailable, "The catalog folder is missing or unreachable.");
                }

                var seed = await SeedAsync(resolved, cancellationToken).ConfigureAwait(false);
                if (seed.Outcome == SeedOutcome.Seeded)
                {
                    return SetLoaded(resolved, seed.Bytes!, catalogDirectory, seeded: true);
                }

                if (seed.Outcome == SeedOutcome.Failed)
                {
                    return SetFatal(ErrorCode.CatalogWriteFailed, seed.Detail ?? "The template could not be written.");
                }

                continue;
            }

            byte[] bytes;
            try
            {
                if (new FileInfo(resolved).Length > CatalogFile.MaxCatalogBytes)
                {
                    return SetFatal(ErrorCode.CatalogMalformed, "The file is too large to be a catalog.");
                }

                bytes = await File.ReadAllBytesAsync(resolved, cancellationToken).ConfigureAwait(false);
            }
            catch (FileNotFoundException)
            {
                continue;
            }
            catch (IOException ex) when (IsFolderUnavailable(ex))
            {
                return SetFatal(ErrorCode.CatalogFolderUnavailable, ex.Message);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return SetFatal(ErrorCode.CatalogUnreadable, ex.Message);
            }

            return SetLoaded(resolved, bytes, catalogDirectory, seeded: false);
        }

        return SetFatal(ErrorCode.CatalogUnreadable, "The catalog file kept appearing and disappearing while it was read.");
    }

    /// <summary>
    /// Writes the commented template to a temp beside the target and publishes it without overwriting,
    /// so a file another writer created meanwhile is never replaced (CAT-01).
    /// </summary>
    private async Task<(SeedOutcome Outcome, byte[]? Bytes, string? Detail)> SeedAsync(string resolved, CancellationToken cancellationToken)
    {
        var files = _service.FileOperations;
        var template = CatalogFile.SeedTemplateBytes();
        var temp = CatalogService.TempPathFor(resolved);
        try
        {
            await files.WriteDurableAsync(temp, template, cancellationToken).ConfigureAwait(false);
            await files.PublishNewAsync(temp, resolved, cancellationToken).ConfigureAwait(false);
            return (SeedOutcome.Seeded, template, null);
        }
        catch (IOException) when (File.Exists(resolved))
        {
            await DeleteQuietlyAsync(temp).ConfigureAwait(false);
            return (SeedOutcome.AlreadyExists, null, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await DeleteQuietlyAsync(temp).ConfigureAwait(false);
            return (SeedOutcome.Failed, null, ex.Message);
        }
    }

    /// <summary>Deletes a staging file; a failure is ignored because the original error is what the user needs.</summary>
    private async Task DeleteQuietlyAsync(string path)
    {
        try
        {
            await _service.FileOperations.DeleteFileAsync(path, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover hidden temp is harmless; the next successful write in that folder does not depend on it.
        }
    }

    private CatalogLoad SetLoaded(string resolved, byte[] bytes, string? catalogDirectory, bool seeded)
    {
        var parse = CatalogFile.Parse(bytes, _service.Paths, catalogDirectory);
        if (parse.Data is null)
        {
            // D-07: a malformed catalog keeps no baseline, so no save can ever write over it.
            return SetFatal(ErrorCode.CatalogMalformed, parse.MalformedDetail ?? "The file is not a catalog.");
        }

        ResolvedPath = resolved;
        _baseline = bytes;
        Current = new CatalogLoad(Path, seeded, null, parse.Data, parse.Problems);
        return Current;
    }

    private CatalogLoad SetFatal(ErrorCode code, string detail)
    {
        _baseline = null;
        Current = CatalogLoad.FatalLoad(Path, OperationError.Of(code, Path).WithDetail(detail));
        return Current;
    }

    private static bool IsFolderUnavailable(IOException exception) =>
        exception is DirectoryNotFoundException || NetworkUnavailableCodes.Contains(exception.HResult & 0xFFFF);

    private enum SeedOutcome
    {
        Seeded,
        AlreadyExists,
        Failed,
    }
}
