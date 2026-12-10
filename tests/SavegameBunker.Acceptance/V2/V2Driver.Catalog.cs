using System.Collections.Concurrent;
using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using CoreCatalog = SavegameBunker.Core.Catalog;

namespace SavegameBunker.Acceptance.V2;

public sealed partial class V2Driver
{
    // Sessions for null-stamp saves, one per full path, opened lazily so concurrent first saves share one.
    private readonly ConcurrentDictionary<string, Lazy<Task<CoreCatalog.CatalogSession>>> _nullStampSessions = new(StringComparer.Ordinal);

    /// <summary>Opens a new session per load; the session itself is the stamp, so a save on it is checked against the bytes it read (D-01).</summary>
    public async Task<CatalogLoadResult> LoadAsync(string catalogPath)
    {
        var session = await _engine.Catalog.OpenAsync(catalogPath, CancellationToken.None);
        return ToLoadResult(session);
    }

    /// <summary>
    /// Saves on a session. A stamp is the session that loaded the file, so the save runs the D-01 byte
    /// check against what that load read; a stamp from anything else is treated as stale. A null stamp
    /// stands for a caller with nothing loaded: the driver opens one session per path at the first such
    /// save and keeps it, and when that save is refused because the file changed, it repeats the save
    /// once on the reloaded session, which is what a user does by hand after the D-02 reload.
    /// </summary>
    public async Task<CatalogSaveOutcome> SaveAsync(string catalogPath, CatalogData data, LoadStamp? stamp)
    {
        ArgumentNullException.ThrowIfNull(data);
        var coreData = new CoreCatalog.CatalogData(
            data.BackupRootTemplate,
            [.. data.Games.Select(g => new CoreCatalog.CatalogGame(g.Id, g.DisplayName, g.SaveDirTemplate))]);

        if (stamp is not null)
        {
            if (stamp.Token is CoreCatalog.CatalogSession stamped && WindowsPathComparer.Instance.Equals(stamped.Path, catalogPath))
            {
                return ToSaveOutcome(await stamped.SaveAsync(coreData, null, CancellationToken.None));
            }

            return new CatalogSaveOutcome(OutcomeKind.Failed, CatalogSaveFailure.ChangedOnDisk, "The stamp was not taken from a load of this catalog.");
        }

        var session = await _nullStampSessions.GetOrAdd(
            Path.GetFullPath(catalogPath),
            _ => new Lazy<Task<CoreCatalog.CatalogSession>>(() => _engine.Catalog.OpenAsync(catalogPath, CancellationToken.None))).Value;
        if (session.Current.Fatal is not null)
        {
            await session.ReloadAsync(CancellationToken.None);
        }

        var result = await session.SaveAsync(coreData, null, CancellationToken.None);
        if (result.Error?.Code == ErrorCode.CatalogChangedExternally)
        {
            result = await session.SaveAsync(coreData, null, CancellationToken.None);
        }

        return ToSaveOutcome(result);
    }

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

    private static CatalogSaveOutcome ToSaveOutcome(CoreCatalog.CatalogSaveResult result)
    {
        if (result.IsSaved)
        {
            return new CatalogSaveOutcome(OutcomeKind.Created, null);
        }

        var error = result.Error!;
        var failure = error.Code == ErrorCode.CatalogChangedExternally ? CatalogSaveFailure.ChangedOnDisk : CatalogSaveFailure.WriteFailed;
        return new CatalogSaveOutcome(OutcomeKind.Failed, failure, Describe(error));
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
