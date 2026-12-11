using SavegameBunker.Acceptance.Driver;
using CoreBackup = SavegameBunker.Core.Backup;
using CoreCatalog = SavegameBunker.Core.Catalog;
using CoreDomain = SavegameBunker.Core.Domain;
using CoreOutcomes = SavegameBunker.Core.Outcomes;
using CoreProgress = SavegameBunker.Core.Progress;

namespace SavegameBunker.Acceptance.V2;

public sealed partial class V2Driver
{
    private long _operations;

    /// <summary>
    /// Backs up through <c>EnsureBackup</c>. A request that allows reuse stays pending: the reuse decision
    /// is plan 04-07's, and a result of kind Reused cannot be produced before it exists, so 04-07 lifts
    /// this skip, which names <see cref="Slice.Backup"/>. A request that does not is "Back up anyway".
    /// </summary>
    public async Task<BackupOutcome> BackupAsync(
        string catalogPath,
        string gameId,
        BackupRequest request,
        IProgress<long>? progress = null,
        CancellationToken ct = default)
    {
        if (request.AllowReuse)
        {
            return Pending.Op<BackupOutcome>(Slice.Backup, nameof(BackupAsync));
        }

        var load = await OpenCatalogAsync(catalogPath);
        if (load.Fatal is not null)
        {
            return Failed(BackupFailureCode.BackupRootUnavailable, subject: null);
        }

        var entry = load.Data.Games.Single(game => game.Id == gameId);
        var engineRequest = new CoreBackup.EnsureBackupRequest(
            load,
            CoreDomain.GameId.Create(gameId)!,
            CoreBackup.EnsureBackupOptions.ForBackupAnyway,
            new CoreProgress.OperationId(Interlocked.Increment(ref _operations)));

        var result = await _engine.Backup.EnsureBackupAsync(
            engineRequest,
            progress is null ? null : new PackedBytes(progress),
            ct);

        return result.Match(
            created: created => new BackupOutcome(
                OutcomeKind.Created,
                created.Archive.FullPath,
                NameKindOf(created.Archive.Name),
                [],
                LeftOut(created.Notes),
                null),
            reused: reused => new BackupOutcome(
                OutcomeKind.Reused,
                reused.Archive.FullPath,
                NameKindOf(reused.Archive.Name),
                [],
                LeftOut(reused.Notes),
                null),
            partialBackup: partial => new BackupOutcome(
                OutcomeKind.Partial,
                partial.Archive.FullPath,
                NameKindOf(partial.Archive.Name),
                [.. partial.Unreadable.Select(path => path.RelativePath)],
                [.. partial.Unreadable.Select(path => new BackupWarning(BackupWarningKind.SkippedPath, path.RelativePath)), .. LeftOut(partial.Notes)],
                null),
            nothingToProtect: nothing => Failed(
                nothing.Reason == CoreBackup.NothingToProtectReason.SaveFolderMissing
                    ? BackupFailureCode.SaveFolderMissing
                    : BackupFailureCode.SaveFolderEmpty,
                subject: _engine.Paths.Resolve(entry.SaveDirTemplate, null).Value,
                warnings: LeftOut(nothing.Notes)),
            failed: failed => MapFailure(failed, entry.DisplayName),
            cancelled: _ => new BackupOutcome(OutcomeKind.Cancelled, null, null, [], [], null));
    }

    /// <summary>
    /// The acceptance sink counts the bytes packed, which is what v1 reported, so only Packing reports go through.
    /// Synchronous on purpose: <c>Progress&lt;T&gt;</c> posts to the thread pool in a test host and the reports would arrive late.
    /// </summary>
    private sealed class PackedBytes(IProgress<long> sink) : IProgress<CoreProgress.OperationProgress>
    {
        public void Report(CoreProgress.OperationProgress value)
        {
            if (value.Phase == CoreProgress.OperationPhase.Packing)
            {
                sink.Report(value.BytesDone);
            }
        }
    }

    // The subject is what the failure tells the user it is about (BackupOutcome.Subject), as V1Driver reports it.
    private static BackupOutcome MapFailure(CoreBackup.EnsureBackupFailed failed, string displayName)
    {
        var error = failed.Error;
        var first = error.Arguments.Count > 0 ? error.Arguments[0] : null;
        var skipped = failed.Unreadable.Select(path => path.RelativePath).ToList();
        return error.Code switch
        {
            CoreOutcomes.ErrorCode.PathEmpty
                or CoreOutcomes.ErrorCode.PathUnresolvedVariable
                or CoreOutcomes.ErrorCode.PathNotAbsolute
                or CoreOutcomes.ErrorCode.PathUnusable => Failed(BackupFailureCode.PathUnresolvable, displayName),
            CoreOutcomes.ErrorCode.BackupRootUnavailable => Failed(BackupFailureCode.BackupRootUnavailable, first),
            CoreOutcomes.ErrorCode.LayoutSaveFolderContainsBackup
                or CoreOutcomes.ErrorCode.LayoutSaveFolderInsideBackup
                or CoreOutcomes.ErrorCode.LayoutUnknown => Failed(BackupFailureCode.LayoutOverlap, first),
            CoreOutcomes.ErrorCode.SaveFolderUnreadable => Failed(BackupFailureCode.SaveFolderUnreadable, first),
            CoreOutcomes.ErrorCode.AllUnreadable => Failed(BackupFailureCode.AllFilesUnreadable, first, skipped),
            CoreOutcomes.ErrorCode.RenameLimitReached => Failed(BackupFailureCode.RenameLimitReached, first),
            CoreOutcomes.ErrorCode.VerificationFailed => Failed(BackupFailureCode.VerificationFailed, first),
            CoreOutcomes.ErrorCode.WriteFailed => Failed(BackupFailureCode.WriteFailed, first),
            _ => throw new InvalidOperationException($"The driver has no mapping for the backup failure {error.Code}."),
        };
    }

    private static BackupOutcome Failed(
        BackupFailureCode code,
        string? subject,
        IReadOnlyList<string>? skipped = null,
        IReadOnlyList<BackupWarning>? warnings = null) =>
        new(OutcomeKind.Failed, null, null, skipped ?? [], warnings ?? [], code, subject);

    private static List<BackupWarning> LeftOut(IReadOnlyList<CoreBackup.BackupNote> notes) =>
        [.. notes.Select(note => new BackupWarning(BackupWarningKind.LeftOutFolder, note.RelativePath))];

    private static ArchiveNameKind NameKindOf(CoreDomain.ArchiveName name) =>
        name.IsLegacySafetyCopy ? ArchiveNameKind.PreRestore
        : name.Kind == CoreDomain.ArchiveKind.Partial ? ArchiveNameKind.Partial
        : ArchiveNameKind.Plain;

    /// <summary>
    /// Lists through the Core store. A catalog, game or backup root that cannot be used is reported as not
    /// readable, as v1 does: nothing was looked at.
    /// </summary>
    public async Task<ArchiveListing> ListArchivesAsync(string catalogPath, string gameId)
    {
        var load = await OpenCatalogAsync(catalogPath);
        if (load.Fatal is not null
            || CoreDomain.GameId.Create(gameId) is not { } id
            || !load.Data.Games.Any(game => game.Id == gameId)
            || _engine.Catalog.ResolveBackupRoot(load.Data.BackupRootTemplate, load.Path) is not { IsSuccess: true } root)
        {
            return new ArchiveListing(false, []);
        }

        var listing = _engine.Archives.List(root.Value, id);
        return new ArchiveListing(
            listing.Readable,
            [.. listing.Archives.Select(archive => new ArchiveInfo(archive.FullPath, archive.TakenAt, archive.SizeBytes, NameKindOf(archive)))]);
    }

    public async Task<DeleteOutcome> DeleteArchiveAsync(string archivePath) =>
        new((await _engine.Archives.DeleteAsync(archivePath, CancellationToken.None)).IsSuccess ? OutcomeKind.Deleted : OutcomeKind.Failed);

    /// <summary>The catalog is read synchronously because the interface member is; the test host has no synchronization context to deadlock on.</summary>
    public bool IsBackupRootReachable(string catalogPath)
    {
        var load = OpenCatalogAsync(catalogPath).GetAwaiter().GetResult();
        return load.Fatal is null
            && _engine.Catalog.ResolveBackupRoot(load.Data.BackupRootTemplate, load.Path) is { IsSuccess: true } root
            && _engine.Archives.IsRootReachable(root.Value);
    }

    /// <summary>The size a backup would archive; 0 for a catalog or game that cannot be used, as v1 answers.</summary>
    public async Task<long> ComputeSaveDataSizeAsync(string catalogPath, string gameId)
    {
        var load = await OpenCatalogAsync(catalogPath);
        if (load.Fatal is not null
            || CoreDomain.GameId.Create(gameId) is not { } id
            || !load.Data.Games.Any(game => game.Id == gameId))
        {
            return 0;
        }

        return await _engine.SaveFolders.ComputeSaveDataSizeAsync(load, id, CancellationToken.None);
    }

    public long? TryGetAvailableFreeSpace(string path) => CoreBackup.FreeSpace.TryGet(path);

    // A safety copy wins over partial, as restore treats it as the safety copy first.
    private static ArchiveNameKind NameKindOf(CoreBackup.StoredArchive archive) =>
        archive.IsLegacySafetyCopy ? ArchiveNameKind.PreRestore
        : archive.Kind == CoreDomain.ArchiveKind.Partial ? ArchiveNameKind.Partial
        : ArchiveNameKind.Plain;

    // Not named LoadAsync: the Catalog partial already has a public LoadAsync with a different result type.
    private async Task<CoreCatalog.CatalogLoad> OpenCatalogAsync(string catalogPath) =>
        (await _engine.Catalog.OpenAsync(catalogPath, CancellationToken.None)).Current;
}
