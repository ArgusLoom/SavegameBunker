using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using CoreBackup = SavegameBunker.Core.Backup;
using CoreCatalog = SavegameBunker.Core.Catalog;
using CoreDomain = SavegameBunker.Core.Domain;
using CoreOutcomes = SavegameBunker.Core.Outcomes;
using CoreProgress = SavegameBunker.Core.Progress;
using CoreRestore = SavegameBunker.Core.Restore;

namespace SavegameBunker.Acceptance.V2;

public sealed partial class V2Driver
{
    /// <summary>
    /// Restores through <see cref="CoreRestore.IRestoreEngine"/>. The question is asked before any write, so the prompt
    /// names no safety archive; the archives it lists are the ones in the game's folder at the moment of the question.
    /// </summary>
    public async Task<RestoreOutcome> RestoreAsync(
        string catalogPath,
        string gameId,
        string archivePath,
        Func<PromptInfo, bool> confirm,
        IProgress<int>? progress = null,
        CancellationToken ct = default)
    {
        CoreCatalog.CatalogLoad load = await OpenCatalogAsync(catalogPath);
        if (load.Fatal is not null)
        {
            throw new InvalidOperationException($"The driver has no mapping for a catalog that failed to load ({load.Fatal.Code}).");
        }

        if (CoreDomain.GameId.Create(gameId) is not { } id)
        {
            throw new InvalidOperationException($"The driver has no mapping for the game id '{gameId}'.");
        }

        CoreCatalog.CatalogGame entry = load.Data.Games.Single(game => game.Id == gameId);
        CoreBackup.StoredArchive archive = ArchiveFor(load, id, archivePath);
        List<PromptRecord> prompts = [];

        CoreRestore.RestoreOutcome outcome = await _engine.Restore.RestoreAsync(
            new CoreRestore.RestoreRequest(load, id, archive, new CoreProgress.OperationId(Interlocked.Increment(ref _operations))),
            (prompt, _) =>
            {
                PromptInfo info = new(prompt.SaveFolder, null, ArchivesPresent(load, id));
                bool answer = confirm(info);
                prompts.Add(new PromptRecord(info, answer));
                return ValueTask.FromResult(answer);
            },
            onSwapBegin: null,
            progress is null ? null : new RestoreSteps(progress),
            ct);

        return outcome.Match(
            restored: restored => Restored(restored, prompts),
            declined: _ => new RestoreOutcome(OutcomeKind.Declined, null, null, null, prompts, []),
            stopped: stopped => MapStopped(stopped, prompts, entry.DisplayName),
            failed: failed => MapFailed(failed.Error, prompts, entry.DisplayName),
            cancelled: _ => new RestoreOutcome(OutcomeKind.Cancelled, null, null, null, prompts, []));
    }

    /// <summary>
    /// Reports 1, 2 and 3 on the first Walking, Extracting and Swapping report. Synchronous, like
    /// <c>PackedBytes</c>: a <c>Progress&lt;T&gt;</c> would post to the thread pool and arrive late.
    /// </summary>
    private sealed class RestoreSteps(IProgress<int> sink) : IProgress<CoreProgress.OperationProgress>
    {
        private bool _walking;
        private bool _extracting;
        private bool _swapping;

        public void Report(CoreProgress.OperationProgress value)
        {
            if (value.Phase == CoreProgress.OperationPhase.Walking && !_walking)
            {
                _walking = true;
                sink.Report(1);
            }
            else if (value.Phase == CoreProgress.OperationPhase.Extracting && !_extracting)
            {
                _extracting = true;
                sink.Report(2);
            }
            else if (value.Phase == CoreProgress.OperationPhase.Swapping && !_swapping)
            {
                _swapping = true;
                sink.Report(3);
            }
        }
    }

    // The listing's record when the path is one it returns; otherwise a placeholder. The engine reads only FullPath.
    private CoreBackup.StoredArchive ArchiveFor(CoreCatalog.CatalogLoad load, GameId game, string archivePath)
    {
        Result<string> root = _engine.Catalog.ResolveBackupRoot(load.Data.BackupRootTemplate, load.Path);
        if (root.IsSuccess)
        {
            CoreBackup.StoredArchive? listed = _engine.Archives.List(root.Value, game).Archives.FirstOrDefault(
                archive => WindowsPathComparer.Instance.Equals(archive.FullPath, archivePath));
            if (listed is not null)
            {
                return listed;
            }
        }

        return new CoreBackup.StoredArchive(
            game,
            Path.GetFileName(archivePath),
            archivePath,
            ArchiveName.Parse(Path.GetFileName(archivePath)),
            DateTime.MinValue,
            DateTimeOffset.MinValue,
            ArchiveKind.Complete,
            false,
            0);
    }

    private IReadOnlyList<string> ArchivesPresent(CoreCatalog.CatalogLoad load, GameId game)
    {
        Result<string> root = _engine.Catalog.ResolveBackupRoot(load.Data.BackupRootTemplate, load.Path);
        return root.IsSuccess
            ? [.. _engine.Archives.List(root.Value, game).Archives.Select(archive => archive.FullPath)]
            : [];
    }

    private static RestoreOutcome Restored(CoreRestore.RestoreRestored restored, IReadOnlyList<PromptRecord> prompts)
    {
        List<RestoreWarning> warnings = [];
        if (restored.LeftoverPath is not null)
        {
            warnings.Add(new RestoreWarning(RestoreWarningKind.LeftoverFolder, restored.LeftoverPath));
        }

        warnings.AddRange(restored.FoundLeftovers.Select(leftover => new RestoreWarning(RestoreWarningKind.LeftoverFolder, leftover.Path)));
        CoreBackup.BackupArchiveRef? safety = restored.SafetyCopy;
        return new RestoreOutcome(
            OutcomeKind.Restored,
            safety?.FullPath,
            safety is null ? null : NameKindOf(safety.Name),
            null,
            prompts,
            warnings);
    }

    // A safety copy that does not cover the live folder stops the restore. Unreadable paths and a partial archive are
    // the incomplete case; every other refusal of the gate is a failed safety copy.
    private static RestoreOutcome MapStopped(CoreRestore.RestoreStopped stopped, IReadOnlyList<PromptRecord> prompts, string displayName) =>
        stopped.SafetyCopyResult.Match(
            created: _ => throw new InvalidOperationException("The driver has no mapping for a stopped restore whose safety copy was created."),
            reused: _ => throw new InvalidOperationException("The driver has no mapping for a stopped restore whose safety copy was reused."),
            partialBackup: partial => Incomplete(displayName, prompts, partial.Unreadable),
            nothingToProtect: _ => Failed(RestoreFailureCode.SafetyBackupFailed, displayName, prompts),
            failed: failed => failed.Error.Code is CoreOutcomes.ErrorCode.SaveFilesUnreadable or CoreOutcomes.ErrorCode.AllUnreadable
                ? Incomplete(displayName, prompts, failed.Unreadable)
                : Failed(RestoreFailureCode.SafetyBackupFailed, displayName, prompts, detail: failed.Error.Detail),
            cancelled: _ => throw new InvalidOperationException("The driver has no mapping for a stopped restore whose safety copy was cancelled."));

    // Deliberately coarse: several engine codes share SwapFailed and RecoveryPending is not mapped, because the contract
    // is shared with v1. The Core tests assert the exact code and the journal.
    private static RestoreOutcome MapFailed(OperationError error, IReadOnlyList<PromptRecord> prompts, string displayName)
    {
        string? first = error.Arguments.Count > 0 ? error.Arguments[0] : null;
        return error.Code switch
        {
            CoreOutcomes.ErrorCode.PathEmpty
                or CoreOutcomes.ErrorCode.PathUnresolvedVariable
                or CoreOutcomes.ErrorCode.PathNotAbsolute
                or CoreOutcomes.ErrorCode.PathUnusable
                or CoreOutcomes.ErrorCode.SaveFolderNoSibling
                or CoreOutcomes.ErrorCode.SaveFolderParentMissing
                or CoreOutcomes.ErrorCode.SaveFolderChanged => Failed(RestoreFailureCode.PathUnresolvable, displayName, prompts, error.Detail),
            CoreOutcomes.ErrorCode.LayoutSaveFolderContainsBackup
                or CoreOutcomes.ErrorCode.LayoutSaveFolderInsideBackup
                or CoreOutcomes.ErrorCode.LayoutUnknown => Failed(RestoreFailureCode.LayoutOverlap, displayName, prompts, error.Detail),
            CoreOutcomes.ErrorCode.ArchiveNotInBackupFolder => Failed(RestoreFailureCode.ArchiveNotInBackupFolder, displayName, prompts, error.Detail),
            CoreOutcomes.ErrorCode.ArchiveNotFound
                or CoreOutcomes.ErrorCode.ArchiveCorrupt
                or CoreOutcomes.ErrorCode.ArchiveManifestInvalid
                or CoreOutcomes.ErrorCode.ArchiveEmpty
                or CoreOutcomes.ErrorCode.ArchiveLocked
                or CoreOutcomes.ErrorCode.ArchiveCloudUnavailable
                or CoreOutcomes.ErrorCode.ArchiveUnreadable
                or CoreOutcomes.ErrorCode.ArchiveGameMismatch
                or CoreOutcomes.ErrorCode.WriteFailed
                or CoreOutcomes.ErrorCode.ArchiveEntryEmpty
                or CoreOutcomes.ErrorCode.ArchiveEntryRooted
                or CoreOutcomes.ErrorCode.ArchiveEntryTraversal
                or CoreOutcomes.ErrorCode.ArchiveEntryEmptySegment
                or CoreOutcomes.ErrorCode.ArchiveEntryInvalidCharacter
                or CoreOutcomes.ErrorCode.ArchiveEntryReservedName
                or CoreOutcomes.ErrorCode.ArchiveEntryTrailingDotOrSpace => Failed(RestoreFailureCode.ArchiveUnreadable, displayName, prompts, error.Detail),
            CoreOutcomes.ErrorCode.ArchiveTooLarge => Failed(RestoreFailureCode.ArchiveTooLarge, displayName, prompts, error.Detail),
            CoreOutcomes.ErrorCode.VerificationFailed => Failed(RestoreFailureCode.VerificationFailed, first, prompts, error.Detail),
            CoreOutcomes.ErrorCode.SaveFolderInUse
                or CoreOutcomes.ErrorCode.SwapFailed
                or CoreOutcomes.ErrorCode.RestoreInterrupted
                or CoreOutcomes.ErrorCode.JournalFolderUnavailable => Failed(RestoreFailureCode.SwapFailed, displayName, prompts, error.Detail),
            CoreOutcomes.ErrorCode.BackupRootUnavailable => Failed(RestoreFailureCode.SafetyBackupFailed, displayName, prompts, error.Detail),
            CoreOutcomes.ErrorCode.SavesChangedDuringRestore => Failed(RestoreFailureCode.SafetyBackupIncomplete, displayName, prompts, error.Detail),
            _ => throw new InvalidOperationException($"The driver has no mapping for the restore failure {error.Code}."),
        };
    }

    private static RestoreOutcome Incomplete(string displayName, IReadOnlyList<PromptRecord> prompts, IReadOnlyList<CoreBackup.UnreadablePath> unreadable) =>
        Failed(
            RestoreFailureCode.SafetyBackupIncomplete,
            displayName,
            prompts,
            warnings: [.. unreadable.Select(path => new RestoreWarning(RestoreWarningKind.SkippedPath, path.RelativePath))]);

    private static RestoreOutcome Failed(
        RestoreFailureCode code,
        string? subject,
        IReadOnlyList<PromptRecord> prompts,
        string? detail = null,
        IReadOnlyList<RestoreWarning>? warnings = null) =>
        new(OutcomeKind.Failed, null, null, code, prompts, warnings ?? [], subject, detail);
}
