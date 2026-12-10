using System.Text;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Catalog;

/// <summary>
/// Chooses the catalog, opens it and resolves its backup root (CAT-01, CAT-02). The catalog file is
/// the entire configuration (SPEC "Catalog"), so this is where the app learns what it manages; the
/// writer rules live in the <see cref="CatalogSession"/> it opens.
/// </summary>
/// <remarks>
/// Built once inside <see cref="EngineServices.Create"/>, never by hand, so App, the acceptance
/// driver and Core tests share one wiring.
/// </remarks>
public sealed class CatalogService
{
    /// <summary>The catalog file name used when no path is given on the command line.</summary>
    public const string DefaultFileName = "games.json";

    internal CatalogService(
        PathResolver paths,
        AppLocations locations,
        IFileOperations fileOperations,
        BoundedCanonicalizer canonicalizer,
        LayoutChecker layout)
    {
        Paths = paths;
        Locations = locations;
        FileOperations = fileOperations;
        Canonicalizer = canonicalizer;
        Layout = layout;
    }

    /// <summary>The marker file name under <see cref="AppLocations.LocalDataRoot"/>.</summary>
    internal const string OpenCatalogMarkerName = "open-catalog.txt";

    // A path is far shorter; anything bigger is not a marker this app wrote.
    private const int MaxMarkerBytes = 4 * 1024;

    internal PathResolver Paths { get; }

    internal AppLocations Locations { get; }

    internal IFileOperations FileOperations { get; }

    internal BoundedCanonicalizer Canonicalizer { get; }

    internal LayoutChecker Layout { get; }

    /// <summary><c>games.json</c> beside the program: the catalog when the command line names none (CAT-01).</summary>
    public string DefaultCatalogPath => Path.Combine(Locations.ExeDirectory, DefaultFileName);

    /// <summary>
    /// Picks the catalog from the command line: the first argument when it is not blank, otherwise
    /// <see cref="DefaultCatalogPath"/>. Nothing is remembered between runs, so one program can
    /// drive any number of catalogs, and a setting never chooses which catalog loads (CAT-01). An argument
    /// that is not a path at all (an illegal character, an unsupported form, too long) comes back as given,
    /// so the session reports it as an unreadable catalog in the window instead of the start failing.
    /// </summary>
    public string ResolveCatalogPath(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Count == 0 || string.IsNullOrWhiteSpace(args[0]))
        {
            return DefaultCatalogPath;
        }

        try
        {
            return Path.GetFullPath(args[0]);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return args[0];
        }
    }

    /// <summary>
    /// Expands a catalog's <c>backupRoot</c>. A relative value resolves next to the catalog file, so a
    /// program and its catalog on a removable drive keep pointing at their own backups whatever drive
    /// letter Windows hands out (SPEC "Backup destination"). A missing value gives
    /// <see cref="ErrorCode.PathEmpty"/>: no backup folder is configured yet.
    /// </summary>
    /// <param name="template">The <c>backupRoot</c> value as written in the catalog.</param>
    /// <param name="catalogPath">The catalog path as given; its folder is the base for a relative template.</param>
    public Result<string> ResolveBackupRoot(string? template, string catalogPath)
    {
        ArgumentNullException.ThrowIfNull(catalogPath);
        return Paths.Resolve(template, CatalogDirectory(catalogPath));
    }

    /// <summary>
    /// Opens a session on the catalog at <paramref name="path"/>: loads it, seeds an absent one, or
    /// reports why it cannot be used. Never throws for a file problem; the outcome is in
    /// <see cref="CatalogSession.Current"/>.
    /// </summary>
    /// <param name="path">The catalog path as given, usually from <see cref="ResolveCatalogPath"/>.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    public async Task<CatalogSession> OpenAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(path);
        var session = new CatalogSession(this, path);
        await session.ReloadAsync(cancellationToken).ConfigureAwait(false);
        return session;
    }

    private string OpenCatalogMarkerPath => Path.Combine(Locations.LocalDataRoot, OpenCatalogMarkerName);

    /// <summary>
    /// Records which catalog this copy has open in <c>open-catalog.txt</c> under the per-user data folder,
    /// so a second copy can name it in its notice (CAT-06). Written through a temp and a rename, like every
    /// other file the app writes, so a reader never sees half a path. Never throws; a failure only means a
    /// later notice cannot name the catalog.
    /// </summary>
    /// <param name="catalogPath">The catalog path this copy opened.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    public async Task<Result<string>> RecordOpenCatalogAsync(string catalogPath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalogPath);
        var marker = OpenCatalogMarkerPath;
        var temp = TempPathFor(marker);
        try
        {
            await FileOperations.CreateDirectoryAsync(Locations.LocalDataRoot, cancellationToken).ConfigureAwait(false);
            await FileOperations.WriteDurableAsync(temp, Encoding.UTF8.GetBytes(catalogPath), cancellationToken).ConfigureAwait(false);
            if (File.Exists(marker))
            {
                await FileOperations.ReplaceFileAsync(temp, marker, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await FileOperations.PublishNewAsync(temp, marker, cancellationToken).ConfigureAwait(false);
            }

            return Result.Ok(marker);
        }
        catch (OperationCanceledException)
        {
            await DeleteMarkerFileQuietlyAsync(temp).ConfigureAwait(false);
            return Result.Cancelled<string>();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await DeleteMarkerFileQuietlyAsync(temp).ConfigureAwait(false);
            return Result.Fail<string>(OperationError.Of(ErrorCode.CatalogWriteFailed, marker).WithDetail(ex.Message));
        }
    }

    /// <summary>
    /// Reads the catalog path the running copy recorded, or null when there is none: the file is absent,
    /// unreadable, larger than 4 KiB, empty or more than one line. Synchronous on purpose, so App startup
    /// can call it before any window exists without blocking on a synchronization context.
    /// </summary>
    public string? ReadOpenCatalogMarker()
    {
        try
        {
            var marker = OpenCatalogMarkerPath;
            if (new FileInfo(marker).Length > MaxMarkerBytes)
            {
                return null;
            }

            var text = Encoding.UTF8.GetString(File.ReadAllBytes(marker));
            var line = text.EndsWith("\r\n", StringComparison.Ordinal) ? text[..^2]
                : text.EndsWith('\n') ? text[..^1]
                : text;
            return line.Length == 0 || line.AsSpan().IndexOfAny('\r', '\n') >= 0 ? null : line;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Deletes the marker when the copy that wrote it exits, so a later second copy that starts before the
    /// next marker is written does not name a previous run's catalog. Best effort: a failure is swallowed
    /// because nothing the user does depends on it. A marker a crash leaves behind stays stale until the
    /// next start rewrites it; that case is accepted.
    /// </summary>
    /// <param name="cancellationToken">Cancels the delete.</param>
    public async Task ClearOpenCatalogMarkerAsync(CancellationToken cancellationToken)
    {
        try
        {
            await FileOperations.DeleteFileAsync(OpenCatalogMarkerPath, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            // Best effort by contract.
        }
    }

    private async Task DeleteMarkerFileQuietlyAsync(string path)
    {
        try
        {
            await FileOperations.DeleteFileAsync(path, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover hidden temp is harmless.
        }
    }

    /// <summary>The folder of the catalog path as given, or null when it has none (a bare root).</summary>
    internal static string? CatalogDirectory(string catalogPath)
    {
        try
        {
            return Path.GetDirectoryName(Path.GetFullPath(catalogPath));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    /// <summary>
    /// A unique staging name beside <paramref name="targetPath"/>. Unique because two writes sharing one
    /// fixed name would publish each other's bytes; beside the target because a rename only stays atomic
    /// on one volume (D-05).
    /// </summary>
    internal static string TempPathFor(string targetPath) =>
        Path.Combine(
            Path.GetDirectoryName(targetPath) ?? string.Empty,
            $".{Path.GetFileName(targetPath)}.{Guid.NewGuid():N}.tmp");
}
