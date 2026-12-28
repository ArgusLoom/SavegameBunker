using System.IO;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Scan;

namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// <see cref="IShellEngine"/> over the one <see cref="EngineServices"/> instance the composition root built.
/// It keeps the <see cref="CatalogSession"/>, because the session is the one catalog writer (CAT-05).
/// </summary>
internal sealed class ShellEngine : IShellEngine
{
    private readonly EngineServices _engine;
    private CatalogSession? _session;

    /// <summary>
    /// Creates the adapter over <paramref name="engine"/>. <paramref name="journalsFolder"/> is where the restore journals live (the local
    /// data root and "journals"); only the notice that it cannot be listed names it.
    /// </summary>
    public ShellEngine(EngineServices engine, string journalsFolder = "")
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(journalsFolder);
        _engine = engine;
        JournalsFolder = journalsFolder;
    }

    /// <inheritdoc />
    public string JournalsFolder { get; }

    /// <inheritdoc />
    public Task<RecoveryScan> ScanRecoveryAsync(CancellationToken cancellationToken) => _engine.Recovery.ScanAsync(cancellationToken);

    /// <inheritdoc />
    public Task<RecoveryAssessment> AssessRecoveryAsync(JournalEntry entry, IProgress<long>? bytes, CancellationToken cancellationToken) =>
        _engine.Recovery.AssessAsync(entry, bytes, cancellationToken);

    /// <inheritdoc />
    public Task<RecoveryOutcome> ExecuteRecoveryAsync(RecoveryAssessment shown, RecoveryChoice? choice, IProgress<long>? bytes, CancellationToken cancellationToken) =>
        _engine.Recovery.ExecuteAsync(shown, choice, bytes, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<GameLeftover>> FindLeftoversAsync(CatalogLoad catalog, CancellationToken cancellationToken) =>
        _engine.Leftovers.FindAsync(catalog, cancellationToken);

    /// <inheritdoc />
    public OperationQueue Queue => _engine.Queue;

    /// <inheritdoc />
    public async Task<CatalogLoad> LoadCatalogAsync(string path, CancellationToken cancellationToken)
    {
        _session = await _engine.Catalog.OpenAsync(path, cancellationToken).ConfigureAwait(false);
        return _session.Current;
    }

    /// <inheritdoc />
    public async Task RecordOpenCatalogAsync(string path, CancellationToken cancellationToken) =>
        _ = await _engine.Catalog.RecordOpenCatalogAsync(path, cancellationToken).ConfigureAwait(false);

    /// <inheritdoc />
    public Task<EnsureBackupResult> BackUpAsync(EnsureBackupRequest request, IProgress<OperationProgress>? progress, CancellationToken cancellationToken) =>
        _engine.Backup.EnsureBackupAsync(request, progress, cancellationToken);

    /// <inheritdoc />
    public Task<RestoreOutcome> RestoreAsync(
        RestoreRequest request,
        Func<RestorePrompt, CancellationToken, ValueTask<bool>> confirm,
        Action? onSwapBegin,
        IProgress<OperationProgress>? progress,
        CancellationToken cancellationToken) =>
        _engine.Restore.RestoreAsync(request, confirm, onSwapBegin, progress, cancellationToken);

    /// <inheritdoc />
    public Task<StatusReport> CheckStatusAfterRestoreAsync(CatalogLoad catalog, GameId game, DateTime restoredArchiveTakenAt, CancellationToken cancellationToken) =>
        _engine.Status.CheckAsync(catalog, game, restoredArchiveTakenAt, cancellationToken);

    /// <inheritdoc />
    public ArchiveListing ListArchives(string? backupRoot, GameId game) => _engine.Archives.List(backupRoot, game);

    /// <inheritdoc />
    public async Task<Result<string>> DeleteArchiveAsync(CatalogLoad catalog, GameId game, string archivePath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(archivePath);
        OperationError notFound = OperationError.Of(ErrorCode.ArchiveNotFound, archivePath);
        if (!catalog.Data.Games.Any(entry => entry.Id == game.Value))
        {
            return Result.Fail<string>(notFound);
        }

        Result<string> root = ResolveBackupRoot(catalog);
        if (!root.IsSuccess)
        {
            return Result.Fail<string>(root.Error!);
        }

        ArchiveListing listing = _engine.Archives.List(root.Value, game);
        if (!listing.Readable)
        {
            return Result.Fail<string>(OperationError.Of(ErrorCode.ArchiveUnreadable, archivePath));
        }

        // Compared as text, never resolved first: a spelling the listing does not use is refused, so nothing a caller's path
        // leads to can be reached. The file that goes is the listed one.
        StoredArchive? listed = listing.Archives.FirstOrDefault(archive => WindowsPathComparer.Instance.Equals(archive.FullPath, archivePath));
        return listed is null
            ? Result.Fail<string>(notFound)
            : await _engine.Archives.DeleteAsync(listed.FullPath, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public BackupRootPresence ProbeRoot(string? backupRoot) => _engine.Archives.ProbeRoot(backupRoot);

    /// <inheritdoc />
    public long? FreeSpaceOf(string? backupRoot) => FreeSpace.TryGet(backupRoot);

    /// <inheritdoc />
    public Task<StatusReport> CheckStatusAsync(CatalogLoad catalog, GameId game, CancellationToken cancellationToken) =>
        _engine.Status.CheckAsync(catalog, game, null, cancellationToken);

    /// <inheritdoc />
    public string? ResolveSaveFolder(string template)
    {
        Result<string> resolved = _engine.Paths.Resolve(template, null);
        return resolved.IsSuccess ? resolved.Value : null;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<KnownGamePlace>> ProbeKnownGamesAsync(CancellationToken cancellationToken) =>
        Task.Run<IReadOnlyList<KnownGamePlace>>(
            () =>
            {
                List<KnownGamePlace> places = new(KnownGamesCatalog.All.Count);
                foreach (KnownGame game in KnownGamesCatalog.All)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string? path = ResolveSaveFolder(game.SaveDirTemplate);
                    places.Add(new KnownGamePlace(game, path, path is not null && Directory.Exists(path)));
                }

                return places;
            },
            cancellationToken);

    /// <inheritdoc />
    public Task<ScanResult> ScanKnownGamesAsync(CatalogLoad catalog, IProgress<ScanProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return _engine.Scanner.ScanAsync(KnownGamesCatalog.All, catalog.Data.Games, progress, cancellationToken);
    }

    /// <inheritdoc />
    public CatalogLoad CurrentCatalog => (_session ?? throw new InvalidOperationException("No catalog was opened.")).Current;

    /// <inheritdoc />
    public Task<CatalogSaveResult> SaveCatalogAsync(CatalogData data, CatalogEdit edit, CancellationToken cancellationToken) =>
        (_session ?? throw new InvalidOperationException("No catalog was opened.")).SaveAsync(data, edit, cancellationToken);

    /// <inheritdoc />
    public async Task<FolderProbe> ProbeFolderAsync(CatalogLoad catalog, string folderText, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(folderText);
        Result<string> resolved = _engine.Catalog.ResolveBackupRoot(folderText, catalog.Path);
        if (!resolved.IsSuccess)
        {
            return new FolderProbe(null, null, UnknownVariableOf(resolved.Error!));
        }

        // The same comparison the writer makes before it accepts a new backup folder: every save folder against the folder
        // and every archive folder under it, on resolved paths. Only an overlap refuses; an unknown layout does not (CAT-04).
        List<LayoutGame> games = [];
        foreach (CatalogGame game in catalog.Data.Games)
        {
            if (GameId.Create(game.Id) is { } id)
            {
                Result<string> save = _engine.Paths.Resolve(game.SaveDirTemplate, null);
                games.Add(new LayoutGame(id, save.IsSuccess ? save.Value : null));
            }
        }

        IReadOnlyList<GameLayout> layouts = await _engine.Layout.CheckAsync(resolved.Value, games, cancellationToken).ConfigureAwait(false);
        foreach (GameLayout layout in layouts)
        {
            if (layout.Verdict is LayoutOverlap overlap)
            {
                string name = catalog.Data.Games.FirstOrDefault(game => game.Id == layout.Id.Value)?.DisplayName ?? layout.Id.Value;
                return new FolderProbe(resolved.Value, new FolderOverlap(name, overlap.Relation));
            }
        }

        return new FolderProbe(resolved.Value, null);
    }

    /// <inheritdoc />
    public async Task<SaveFolderProbe> ProbeSaveFolderAsync(CatalogLoad catalog, GameId game, string folderText, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(folderText);
        Result<string> candidate = _engine.Paths.Resolve(folderText.Trim(), null);
        if (!candidate.IsSuccess)
        {
            return new SaveFolderProbe(null, SaveFolderKind.Missing, 0, 0, null, null, false, UnknownVariable: UnknownVariableOf(candidate.Error!));
        }

        (LayoutVerdict? verdict, string? sharedWith) = await CompareWithListAsync(catalog, game, candidate.Value!, cancellationToken).ConfigureAwait(false);
        FolderOverlap? overlap = null;
        string? backupFolder = null;
        bool cannotCheck = false;
        if (verdict is LayoutOverlap found)
        {
            string name = catalog.Data.Games.FirstOrDefault(entry => entry.Id == game.Value)?.DisplayName ?? game.Value;
            overlap = new FolderOverlap(name, found.Relation);
            backupFolder = found.BackupFolder;
        }
        else if (verdict is LayoutUnknown)
        {
            cannotCheck = true;
        }

        WalkResult walk = await _engine.SaveFolders.WalkAsync(candidate.Value!, cancellationToken).ConfigureAwait(false);
        Snapshot snapshot = walk.Snapshot;
        SaveFolderKind kind = File.Exists(candidate.Value) ? SaveFolderKind.File
            : snapshot.Presence == Presence.Missing ? SaveFolderKind.Missing
            : snapshot.Unreadable.Any(path => path.RelativePath == ".") ? SaveFolderKind.Unreadable
            : SaveFolderKind.Found;
        return new SaveFolderProbe(
            candidate.Value, kind, snapshot.Files.Count, snapshot.Files.Sum(file => file.Length), overlap, backupFolder, cannotCheck, sharedWith, IsWholeFolder(candidate.Value!));
    }

    /// <inheritdoc />
    public async Task<bool> OverlapsBackupFolderAsync(CatalogLoad catalog, GameId game, string saveFolder, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return (await CompareWithListAsync(catalog, game, saveFolder, cancellationToken).ConfigureAwait(false)).Verdict is LayoutOverlap;
    }

    private static string? UnknownVariableOf(OperationError error) =>
        error.Code == ErrorCode.PathUnresolvedVariable ? error.Arguments[0] : null;

    private static readonly string[] WholeFolders = ["%DOCUMENTS%", "%SAVEDGAMES%", "%APPDATA%", "%LOCALAPPDATA%", "%USERPROFILE%"];

    // One of those folders, or a folder that holds one of them. No game owns such a folder alone.
    private bool IsWholeFolder(string folder) =>
        WholeFolders.Any(name => ResolveSaveFolder(name) is { } known && WindowsPathComparer.IsSameOrInside(known, folder));

    private async Task<(LayoutVerdict? Verdict, string? SharedWith)> CompareWithListAsync(CatalogLoad catalog, GameId game, string candidate, CancellationToken cancellationToken)
    {
        // The same comparison the writer makes before it accepts the change: this game's save folder is the candidate, every other game
        // keeps its own, and the backup folder is the one the games list names, resolved the way the catalog resolves it.
        string? backupRoot = null;
        if (catalog.Data.BackupRootTemplate is { } template)
        {
            Result<string> root = _engine.Catalog.ResolveBackupRoot(template, catalog.Path);
            backupRoot = root.IsSuccess ? root.Value : null;
        }

        List<LayoutGame> games = [];
        string? sharedWith = null;
        bool inList = false;
        foreach (CatalogGame entry in catalog.Data.Games)
        {
            if (GameId.Create(entry.Id) is not { } id)
            {
                continue;
            }

            if (id == game)
            {
                inList = true;
                games.Add(new LayoutGame(id, candidate));
                continue;
            }

            Result<string> save = _engine.Paths.Resolve(entry.SaveDirTemplate, null);
            games.Add(new LayoutGame(id, save.IsSuccess ? save.Value : null));

            // Two games may share a folder; the player is told, because a restore of one replaces the saves of the other.
            if (save is { IsSuccess: true, Value: { } other }
                && (WindowsPathComparer.IsSameOrInside(other, candidate) || WindowsPathComparer.IsSameOrInside(candidate, other)))
            {
                sharedWith ??= entry.DisplayName;
            }
        }

        // A game that is not in the list yet (Add a game) is checked as the writer will see it: one more game beside the others.
        if (!inList)
        {
            games.Add(new LayoutGame(game, candidate));
        }

        IReadOnlyList<GameLayout> layouts = await _engine.Layout.CheckAsync(backupRoot, games, cancellationToken).ConfigureAwait(false);
        return (layouts.FirstOrDefault(layout => layout.Id == game)?.Verdict, sharedWith);
    }

    /// <inheritdoc />
    public Task<Result<RootComparison>> CompareRootsAsync(string fromRoot, string toRoot, IReadOnlyList<GameId> games, CancellationToken cancellationToken) =>
        _engine.Relocator.CompareRootsAsync(fromRoot, toRoot, games, cancellationToken);

    /// <inheritdoc />
    public Task<Result<RelocationReport>> RelocateAsync(
        string fromRoot,
        string toRoot,
        IReadOnlyList<GameId> games,
        IProgress<OperationProgress>? progress,
        OperationId operation,
        CancellationToken cancellationToken) =>
        _engine.Relocator.RelocateAsync(fromRoot, toRoot, games, progress, operation, cancellationToken);

    /// <inheritdoc />
    public string ToSaveTemplate(string absolutePath) => _engine.Paths.ToTemplate(absolutePath);

    /// <inheritdoc />
    public Result<string> ResolveBackupRoot(CatalogLoad load)
    {
        ArgumentNullException.ThrowIfNull(load);
        return _engine.Catalog.ResolveBackupRoot(load.Data.BackupRootTemplate, load.Path);
    }
}
