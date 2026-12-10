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
    /// drive any number of catalogs, and a setting never chooses which catalog loads (CAT-01).
    /// </summary>
    public string ResolveCatalogPath(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return args.Count > 0 && !string.IsNullOrWhiteSpace(args[0])
            ? Path.GetFullPath(args[0])
            : DefaultCatalogPath;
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
