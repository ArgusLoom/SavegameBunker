using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Scan;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>
/// The real engine behind <see cref="IShellEngine"/> with one addition: a backup stops inside the engine, on its own thread, at the
/// first progress report that <c>holdAt</c> accepts, and goes on when the test releases it. A test therefore cancels "in the hashing
/// phase" or "before the archive is published" with no sleep and no race.
/// </summary>
internal sealed class HoldingEngine : IShellEngine
{
    private readonly IShellEngine _inner;
    private readonly Func<OperationProgress, bool> _holdAt;
    private int _held;

    /// <summary>Wraps <paramref name="inner"/>; a backup stops at the first report <paramref name="holdAt"/> accepts.</summary>
    public HoldingEngine(IShellEngine inner, Func<OperationProgress, bool> holdAt)
    {
        _inner = inner;
        _holdAt = holdAt;
    }

    /// <summary>Completed when the backup stopped at the report.</summary>
    public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The held backup goes on once this completes.</summary>
    public TaskCompletionSource Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The reports the engine made, in order, for a test that wants to see the phases.</summary>
    public List<OperationProgress> Reports { get; } = [];

    /// <inheritdoc />
    public OperationQueue Queue => _inner.Queue;

    /// <inheritdoc />
    public Task<CatalogLoad> LoadCatalogAsync(string path, CancellationToken cancellationToken) => _inner.LoadCatalogAsync(path, cancellationToken);

    /// <inheritdoc />
    public Task RecordOpenCatalogAsync(string path, CancellationToken cancellationToken) => _inner.RecordOpenCatalogAsync(path, cancellationToken);

    /// <inheritdoc />
    public Task<EnsureBackupResult> BackUpAsync(EnsureBackupRequest request, IProgress<OperationProgress>? progress, CancellationToken cancellationToken) =>
        _inner.BackUpAsync(request, new Hold(this, progress), cancellationToken);

    /// <inheritdoc />
    public Task<RestoreOutcome> RestoreAsync(
        RestoreRequest request,
        Func<RestorePrompt, CancellationToken, ValueTask<bool>> confirm,
        Action? onSwapBegin,
        IProgress<OperationProgress>? progress,
        CancellationToken cancellationToken) =>
        _inner.RestoreAsync(request, confirm, onSwapBegin, progress, cancellationToken);

    /// <inheritdoc />
    public Task<StatusReport> CheckStatusAfterRestoreAsync(CatalogLoad catalog, GameId game, DateTime restoredArchiveTakenAt, CancellationToken cancellationToken) =>
        _inner.CheckStatusAfterRestoreAsync(catalog, game, restoredArchiveTakenAt, cancellationToken);

    /// <inheritdoc />
    public ArchiveListing ListArchives(string? backupRoot, GameId game) => _inner.ListArchives(backupRoot, game);

    /// <inheritdoc />
    public Task<Result<string>> DeleteArchiveAsync(CatalogLoad catalog, GameId game, string archivePath, CancellationToken cancellationToken) =>
        _inner.DeleteArchiveAsync(catalog, game, archivePath, cancellationToken);

    /// <inheritdoc />
    public Result<string> ResolveBackupRoot(CatalogLoad load) => _inner.ResolveBackupRoot(load);

    /// <inheritdoc />
    public BackupRootPresence ProbeRoot(string? backupRoot) => _inner.ProbeRoot(backupRoot);

    /// <inheritdoc />
    public long? FreeSpaceOf(string? backupRoot) => _inner.FreeSpaceOf(backupRoot);

    /// <inheritdoc />
    public Task<StatusReport> CheckStatusAsync(CatalogLoad catalog, GameId game, CancellationToken cancellationToken) =>
        _inner.CheckStatusAsync(catalog, game, cancellationToken);

    /// <inheritdoc />
    public string? ResolveSaveFolder(string template) => _inner.ResolveSaveFolder(template);

    /// <inheritdoc />
    public Task<IReadOnlyList<KnownGamePlace>> ProbeKnownGamesAsync(CancellationToken cancellationToken) =>
        _inner.ProbeKnownGamesAsync(cancellationToken);

    /// <inheritdoc />
    public Task<ScanResult> ScanKnownGamesAsync(CatalogLoad catalog, IProgress<ScanProgress>? progress, CancellationToken cancellationToken) =>
        _inner.ScanKnownGamesAsync(catalog, progress, cancellationToken);

    /// <inheritdoc />
    public CatalogLoad CurrentCatalog => _inner.CurrentCatalog;

    /// <inheritdoc />
    public Task<CatalogSaveResult> SaveCatalogAsync(CatalogData data, CatalogEdit edit, CancellationToken cancellationToken) =>
        _inner.SaveCatalogAsync(data, edit, cancellationToken);

    /// <inheritdoc />
    public Task<FolderProbe> ProbeFolderAsync(CatalogLoad catalog, string folderText, CancellationToken cancellationToken) =>
        _inner.ProbeFolderAsync(catalog, folderText, cancellationToken);

    /// <inheritdoc />
    public Task<SaveFolderProbe> ProbeSaveFolderAsync(CatalogLoad catalog, GameId game, string folderText, CancellationToken cancellationToken) =>
        _inner.ProbeSaveFolderAsync(catalog, game, folderText, cancellationToken);

    /// <inheritdoc />
    public Task<bool> OverlapsBackupFolderAsync(CatalogLoad catalog, GameId game, string saveFolder, CancellationToken cancellationToken) =>
        _inner.OverlapsBackupFolderAsync(catalog, game, saveFolder, cancellationToken);

    /// <inheritdoc />
    public Task<Result<RootComparison>> CompareRootsAsync(string fromRoot, string toRoot, IReadOnlyList<GameId> games, CancellationToken cancellationToken) =>
        _inner.CompareRootsAsync(fromRoot, toRoot, games, cancellationToken);

    /// <inheritdoc />
    public Task<Result<RelocationReport>> RelocateAsync(
        string fromRoot,
        string toRoot,
        IReadOnlyList<GameId> games,
        IProgress<OperationProgress>? progress,
        OperationId operation,
        CancellationToken cancellationToken) =>
        _inner.RelocateAsync(fromRoot, toRoot, games, new Tap(RelocationTap, progress), operation, cancellationToken);

    /// <summary>
    /// Runs inside the copy to a new backup folder, on the engine's thread, for every report it makes and before the report goes on. A test
    /// cancels the operation from here, so the copy stops between two archives with no sleep and no race.
    /// </summary>
    public Action<OperationProgress>? RelocationTap { get; set; }

    private sealed class Tap(Action<OperationProgress>? tap, IProgress<OperationProgress>? inner) : IProgress<OperationProgress>
    {
        public void Report(OperationProgress value)
        {
            tap?.Invoke(value);
            inner?.Report(value);
        }
    }

    /// <inheritdoc />
    public string ToSaveTemplate(string absolutePath) => _inner.ToSaveTemplate(absolutePath);

    /// <inheritdoc />
    public string JournalsFolder => _inner.JournalsFolder;

    /// <inheritdoc />
    public Task<RecoveryScan> ScanRecoveryAsync(CancellationToken cancellationToken) => _inner.ScanRecoveryAsync(cancellationToken);

    /// <inheritdoc />
    public Task<RecoveryAssessment> AssessRecoveryAsync(JournalEntry entry, IProgress<long>? bytes, CancellationToken cancellationToken) =>
        _inner.AssessRecoveryAsync(entry, bytes, cancellationToken);

    /// <inheritdoc />
    public Task<RecoveryOutcome> ExecuteRecoveryAsync(RecoveryAssessment shown, RecoveryChoice? choice, IProgress<long>? bytes, CancellationToken cancellationToken) =>
        _inner.ExecuteRecoveryAsync(shown, choice, bytes, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<GameLeftover>> FindLeftoversAsync(CatalogLoad catalog, CancellationToken cancellationToken) =>
        _inner.FindLeftoversAsync(catalog, cancellationToken);

    private sealed class Hold(HoldingEngine owner, IProgress<OperationProgress>? next) : IProgress<OperationProgress>
    {
        public void Report(OperationProgress value)
        {
            lock (owner.Reports)
            {
                owner.Reports.Add(value);
            }

            if (owner._holdAt(value) && Interlocked.Exchange(ref owner._held, 1) == 0)
            {
                owner.Entered.TrySetResult();
                owner.Released.Task.Wait(TimeSpan.FromSeconds(60));
            }

            next?.Report(value);
        }
    }
}
