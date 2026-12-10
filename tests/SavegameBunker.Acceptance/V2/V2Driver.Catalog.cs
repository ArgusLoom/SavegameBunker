using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Core.Outcomes;
using CoreCatalog = SavegameBunker.Core.Catalog;

namespace SavegameBunker.Acceptance.V2;

public sealed partial class V2Driver
{
    /// <summary>Opens a new session per load; the session itself is the stamp, so a save on it is checked against the bytes it read (D-01).</summary>
    public async Task<CatalogLoadResult> LoadAsync(string catalogPath)
    {
        var session = await _engine.Catalog.OpenAsync(catalogPath, CancellationToken.None);
        return ToLoadResult(session);
    }

    public Task<CatalogSaveOutcome> SaveAsync(string catalogPath, CatalogData data, LoadStamp? stamp) =>
        Pending.Op<Task<CatalogSaveOutcome>>(Slice.Catalog, nameof(SaveAsync));

    public string DefaultCatalogPath => _engine.Catalog.DefaultCatalogPath;

    public string ResolveCatalogPath(IReadOnlyList<string> args) => _engine.Catalog.ResolveCatalogPath(args);

    public BackupRootResolution ResolveBackupRoot(CatalogLoadResult load)
    {
        ArgumentNullException.ThrowIfNull(load);
        var result = _engine.Catalog.ResolveBackupRoot(load.Data.BackupRootTemplate, load.Path);
        return result.IsSuccess
            ? new BackupRootResolution(true, result.Value, null)
            : new BackupRootResolution(false, null, ToPathFailureKind(result.Error!.Code));
    }

    private static CatalogLoadResult ToLoadResult(CoreCatalog.CatalogSession session)
    {
        var load = session.Current;
        var fatal = load.Fatal;
        return new CatalogLoadResult(
            load.Path,
            load.Seeded,
            fatal is null ? null : ToFatalKind(fatal.Code),
            new CatalogData(
                load.Data.BackupRootTemplate,
                [.. load.Data.Games.Select(g => new GameData(g.Id, g.DisplayName, g.SaveDirTemplate))]),
            [.. load.Problems.Select(ToProblem)],
            fatal is null ? new LoadStamp(session) : null,
            fatal is null ? null : Describe(fatal));
    }

    private static CatalogFatalKind ToFatalKind(ErrorCode code) => code switch
    {
        ErrorCode.CatalogMalformed => CatalogFatalKind.Malformed,
        ErrorCode.CatalogUnreadable or ErrorCode.CatalogFolderUnavailable or ErrorCode.CatalogWriteFailed => CatalogFatalKind.Unreadable,
        _ => throw new InvalidOperationException($"A catalog load returned an error code outside the catalog set: {code}."),
    };

    private static CatalogProblem ToProblem(CoreCatalog.CatalogProblem problem) => new(
        problem.Kind switch
        {
            CoreCatalog.CatalogProblemKind.DuplicateId => CatalogProblemKind.DuplicateId,
            CoreCatalog.CatalogProblemKind.UnsafeId => CatalogProblemKind.UnsafeId,
            CoreCatalog.CatalogProblemKind.MissingId => CatalogProblemKind.MissingId,
            CoreCatalog.CatalogProblemKind.MissingDisplayName => CatalogProblemKind.MissingDisplayName,
            CoreCatalog.CatalogProblemKind.MissingSaveDir => CatalogProblemKind.MissingSaveDir,
            CoreCatalog.CatalogProblemKind.UnresolvableBackupRoot => CatalogProblemKind.UnresolvablePath,
            CoreCatalog.CatalogProblemKind.NullEntry => CatalogProblemKind.NullEntry,
            _ => throw new InvalidOperationException($"Unknown catalog problem kind: {problem.Kind}."),
        },
        problem.Subject ?? $"entry {problem.Position}");

    /// <summary>The engine's report as the contract sees it: the code name and its arguments, so it names the catalog file.</summary>
    private static string Describe(OperationError error) =>
        error.Arguments.Count == 0 ? error.Code.ToString() : $"{error.Code}: {string.Join(", ", error.Arguments)}";
}
