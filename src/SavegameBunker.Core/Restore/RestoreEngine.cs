using System.Runtime.ExceptionServices;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.Core.Restore;

/// <summary>
/// <see cref="IRestoreEngine"/>: replaces a game's saves with an archive's content, the one destructive operation of the
/// app (RST-01 to RST-06, OD13, OD15, OD20, D-01). The order of <see cref="RestoreAsync"/> is the safety argument, it is
/// pinned by the call-log tests, and no step may move:
/// <list type="number">
/// <item><description>Resolve the game; a path failure is returned as it is.</description></item>
/// <item><description>A backup root that is unset or unreachable is <c>BackupRootUnavailable</c>. A cataloged volume root is <c>SaveFolderNoSibling</c> before the overlap check, because that root contains every backup on its volume and the overlap check would hide the refusal. Then the overlap check, which gives the canonical target, the only path a mutating call may receive for the save folder; a target that is itself a volume root or whose parent is not a directory is refused before the question (RST-04).</description></item>
/// <item><description>The archive must be a direct child of the game's archive folder (T-05-10).</description></item>
/// <item><description>Inspect the archive (<see cref="RestoreArchiveInspector"/>): limits, names, membership, game identity. A definitive refusal stops here; a read failure (a lock, access denied, an offline cloud file) lets the question be asked and the inspection runs again after the safety copy (RST-03, research Pitfall 1).</description></item>
/// <item><description>A journal that names the target, or a journals folder that cannot be listed, refuses the restore (RST-06).</description></item>
/// <item><description>A metadata walk of the target for the warning about the newest save.</description></item>
/// <item><description>Ask. Everything up to here only reads, so a declined restore has written nothing (OD13).</description></item>
/// <item><description>Step 1 (Walking), then the readability probe: every save file is opened for shared read, and one that cannot be read stops the restore before any write (OD20).</description></item>
/// <item><description>The safety copy: <c>EnsureBackup</c> with <see cref="EnsureBackupOptions.ForRestoreSafetyCopy"/>, and <see cref="RestoreGate"/> decides whether to go on (OD13, OD15).</description></item>
/// <item><description>Register the restore id in <see cref="ActiveRestores"/> and publish the journal: the first restore mutation (RST-06).</description></item>
/// <item><description>Step 2 (Extracting): extract into the staging sibling, then verify the staging tree against the manifest (RST-03).</description></item>
/// <item><description>Step 3 (Swapping): the save folder is resolved again first, and a different target or a layout failure deletes the staging folder and the journal without touching the live folder (RST-04). From the swap on the caller's token is ignored (RST-13). Move the live folder aside, check that nothing was written to it since the probe and put it back if something was (review finding 1), move the staging folder in, prove by content that the safety copy holds the old folder (review round 4), rename it to the trash name, delete it, delete the journal (D-01).</description></item>
/// </list>
/// Restore never deletes an archive, and no step deletes a folder that may hold saves the safety copy lacks.
/// A failure inside the swap is mapped by <see cref="FolderObserver"/> and <see cref="RestoreRecoveryTable.Decide"/>, the
/// same decision startup recovery would take on the same disk (RST-07). The engine never picks a failure row itself.
/// </summary>
internal sealed class RestoreEngine : IRestoreEngine
{
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(100);
    private const int ProgressStepsPerPhase = 16;

    private readonly CatalogService _catalogs;
    private readonly PathResolver _paths;
    private readonly LayoutChecker _layout;
    private readonly SaveFolders _saveFolders;
    private readonly ArchiveStore _store;
    private readonly IBackupEngine _backup;
    private readonly JournalStore _journals;
    private readonly ActiveRestores _active;
    private readonly IFileOperations _files;
    private readonly TimeProvider _clock;
    private readonly ExtractionVerifier _verifier;
    private readonly AsideCoverageCheck _asideCheck;
    private readonly RestoreArchiveInspector _inspector;

    internal RestoreEngine(
        CatalogService catalogs,
        PathResolver paths,
        LayoutChecker layout,
        SaveFolders saveFolders,
        ArchiveStore store,
        IBackupEngine backup,
        JournalStore journals,
        ActiveRestores active,
        IFileOperations files,
        TimeProvider clock)
    {
        _catalogs = catalogs;
        _paths = paths;
        _layout = layout;
        _saveFolders = saveFolders;
        _store = store;
        _backup = backup;
        _journals = journals;
        _active = active;
        _files = files;
        _clock = clock;
        Hasher hasher = new(files);
        _verifier = new ExtractionVerifier(saveFolders, hasher, files, clock);
        _inspector = new RestoreArchiveInspector(files, clock);
        _asideCheck = new AsideCoverageCheck(saveFolders, hasher);
    }

    /// <inheritdoc />
    public Task<RestoreOutcome> RestoreAsync(
        RestoreRequest request,
        Func<RestorePrompt, CancellationToken, ValueTask<bool>> confirm,
        Action? onSwapBegin,
        IProgress<OperationProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(confirm);
        Attempt attempt = new();
        ProgressThrottle throttle = new(progress, _clock, ProgressInterval, ProgressStepsPerPhase);
        return Cancellable.RunAsync<RestoreOutcome>(
            token => RunAsync(request, confirm, onSwapBegin, progress, throttle, attempt, token),
            () => RestoreOutcome.Cancelled(attempt.CleanupFailed),
            token => CleanUpAsync(attempt, token),
            cancellationToken);
    }

    private async Task<RestoreOutcome> RunAsync(
        RestoreRequest request,
        Func<RestorePrompt, CancellationToken, ValueTask<bool>> confirm,
        Action? onSwapBegin,
        IProgress<OperationProgress>? progress,
        ProgressThrottle throttle,
        Attempt attempt,
        CancellationToken ct)
    {
        // Steps 1 to 7: only reads.
        Result<Prepared> prepared = await PrepareAsync(request, ct).ConfigureAwait(false);
        if (!prepared.IsSuccess)
        {
            return prepared.Error!.Code == ErrorCode.RestoreInterrupted
                ? RestoreOutcome.FailedPendingRecovery(prepared.Error)
                : RestoreOutcome.Failed(prepared.Error);
        }

        Prepared ready = prepared.Value!;
        ResolvedGame game = ready.Game;
        string target = ready.Target;
        OperationId id = request.Operation;

        // Step 8: ask. A declined restore returns here with nothing written and nothing reported.
        RestorePrompt prompt = new(
            request.Game,
            ready.Archive,
            game.SaveFolder,
            target,
            ready.LiveNewestWriteUtc,
            CompletenessOf(ready.Inspection, ready.Archive),
            ready.Inspection.HasStaleManifest);
        if (!await confirm(prompt, ct).ConfigureAwait(false))
        {
            return RestoreOutcome.Declined();
        }

        ct.ThrowIfCancellationRequested();

        // Step 9: step 1 of the progress, then the probe. A cancel from that report stops before the probe.
        throttle.Report(new OperationProgress(id, OperationPhase.Walking, 0, 0, false));
        ct.ThrowIfCancellationRequested();
        (Snapshot Snapshot, EnsureBackupResult? Refusal) probe = await ProbeAsync(target, ct).ConfigureAwait(false);
        if (probe.Refusal is not null)
        {
            return RestoreOutcome.Stopped(probe.Refusal);
        }

        ct.ThrowIfCancellationRequested();

        Snapshot probeSnapshot = probe.Snapshot;
        bool liveExisted = probeSnapshot.Presence == Presence.Present;

        // Step 10: the safety copy, then the one gate that decides whether to go on.
        EnsureBackupResult safety = await _backup.EnsureBackupAsync(
            new EnsureBackupRequest(request.Catalog, request.Game, EnsureBackupOptions.ForRestoreSafetyCopy, id),
            new SafetyCopyRelay(progress),
            ct).ConfigureAwait(false);
        if (!RestoreGate.MayContinue(safety))
        {
            return safety is EnsureBackupCancelled ? RestoreOutcome.Cancelled() : RestoreOutcome.Stopped(safety);
        }

        ct.ThrowIfCancellationRequested();

        BackupArchiveRef? safetyRef = safety.Match<BackupArchiveRef?>(
            created: created => created.Archive,
            reused: reused => reused.Archive,
            partialBackup: _ => null,
            nothingToProtect: _ => null,
            failed: _ => null,
            cancelled: _ => null);
        if (!liveExisted && safetyRef is not null)
        {
            // The folder appeared between the probe and the safety copy: a journal for it would be refused by its own reader.
            return RestoreOutcome.Failed(OperationError.Of(ErrorCode.SavesChangedDuringRestore, target));
        }

        // Step 10a: an archive that could not be judged before the question is judged again now, before any restore write.
        ArchiveInspection inspection = ready.Inspection;
        if (inspection.Verdict != InspectionVerdict.Usable)
        {
            inspection = await _inspector.InspectAsync(ready.Archive.FullPath, request.Game, ct).ConfigureAwait(false);
            if (inspection.Verdict != InspectionVerdict.Usable)
            {
                return RestoreOutcome.Failed(inspection.Error!);
            }

            // The question could not say that the archive's list does not match its files. Asking again now would change the
            // order (ask, safety copy, stage, swap), and nothing is restored that was not asked about (D-04): the next try asks.
            if (inspection.HasStaleManifest)
            {
                OperationError unasked = OperationError.Of(ErrorCode.ArchiveUnreadable, ready.Archive.FullPath)
                    .WithDetail("The archive could not be read before the question, and it needs a new one: its list of files does not match its files.");
                return await FailCleanAsync(attempt, unasked).ConfigureAwait(false);
            }
        }

        // Step 11: register, then publish the journal, the first restore mutation.
        RestorePlan plan = RestorePlan.Create(
            Guid.NewGuid().ToString("N"),
            request.Game,
            game.Game.DisplayName,
            _clock.GetUtcNow().UtcDateTime,
            game.SaveFolder,
            target,
            ready.Archive.FullPath,
            ready.Archive.TakenAt,
            safetyRef?.FullPath,
            game.BackupRoot,
            liveExisted);
        attempt.RestoreId = plan.RestoreId;
        _active.Add(plan.RestoreId);
        string journalPath = Path.Combine(_journals.Folder, plan.RestoreId + ".json");
        attempt.Journal = [journalPath, journalPath + ".tmp"];
        try
        {
            await _journals.PublishAsync(plan, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return await FailCleanAsync(attempt, OperationError.Of(ErrorCode.WriteFailed, _journals.Folder).WithDetail(ex.Message)).ConfigureAwait(false);
        }

        attempt.Journal = [journalPath];
        ct.ThrowIfCancellationRequested();

        // Step 12: extract into the staging sibling.
        ExtractionPlan extraction = inspection.Plan!;
        long payload = extraction.Entries.Sum(entry => entry.Length);
        throttle.Report(new OperationProgress(id, OperationPhase.Extracting, 0, payload, false));
        attempt.Staging = plan.Staging;
        try
        {
            await _files.ExtractArchiveAsync(
                ready.Archive.FullPath,
                plan.Staging,
                extraction,
                new ExtractionReporter(throttle, id, payload),
                ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ArchiveOpener.IsDamagedZip(ex))
        {
            // First: EndOfStreamException is an IOException, and a damaged entry is not a write failure.
            return await FailCleanAsync(attempt, OperationError.Of(ErrorCode.ArchiveCorrupt, ready.Archive.FullPath).WithDetail(ex.Message)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return await FailCleanAsync(attempt, OperationError.Of(ErrorCode.WriteFailed, target).WithDetail(ex.Message)).ConfigureAwait(false);
        }

        ct.ThrowIfCancellationRequested();

        // Step 13: the staging tree must equal the manifest, or the central directory of a legacy archive, before anything moves.
        Result<bool> verified = inspection.Manifest is { } manifest
            ? await _verifier.VerifyAsync(plan.Staging, manifest, ct).ConfigureAwait(false)
            : await _verifier.VerifyLegacyAsync(plan.Staging, ready.Archive.FullPath, ct).ConfigureAwait(false);
        if (!verified.IsSuccess)
        {
            OperationError failure = OperationError.Of(ErrorCode.VerificationFailed, ready.Archive.FullPath)
                .WithDetail(verified.Error!.Detail ?? string.Empty);
            return await FailCleanAsync(attempt, failure).ConfigureAwait(false);
        }

        // Step 14. The link may have been retargeted since the question. A layout failure keeps the error the check
        // returned (an unplugged backup drive is not a moved save folder); only a different canonical target is
        // SaveFolderChanged. Staging and the journal go either way, and the live folder is not touched.
        Result<string> again = await _layout.RequireDisjointAsync(game.BackupRoot!, game.LayoutGames, request.Game, ct).ConfigureAwait(false);
        if (!again.IsSuccess)
        {
            return await FailCleanAsync(attempt, again.Error!).ConfigureAwait(false);
        }

        if (!WindowsPathComparer.Instance.Equals(again.Value, plan.Target))
        {
            return await FailCleanAsync(attempt, OperationError.Of(ErrorCode.SaveFolderChanged, game.SaveFolder)).ConfigureAwait(false);
        }

        // Step 15: the last point a cancellation can take effect.
        ct.ThrowIfCancellationRequested();
        throttle.Report(new OperationProgress(id, OperationPhase.Swapping, 0, 0, false));
        if (onSwapBegin is not null)
        {
            try
            {
                onSwapBegin();
            }
#pragma warning disable CA1031 // The callback is the caller's; every exception is rethrown after the staging folder and the journal are gone.
            catch (Exception ex)
            {
                await DiscardAsync(attempt.Staging, attempt.Journal, CancellationToken.None).ConfigureAwait(false);
                attempt.Staging = null;
                attempt.Journal = [];
                ExceptionDispatchInfo.Capture(ex).Throw();
            }
#pragma warning restore CA1031
        }

        // From here on the token is None and the cleanup of an attempt is off: the journal and the folders belong to recovery.
        attempt.Staging = null;
        attempt.Journal = [];
        RestoreOutcome swapped = await SwapAsync(plan, journalPath, probeSnapshot, safetyRef, game, request.Game, liveExisted).ConfigureAwait(false);
        // Judged after the question too, so an archive that could not be read then is still announced as partial.
        return swapped is RestoreRestored restored
            ? restored.With(CompletenessOf(inspection, ready.Archive), safety.OverRestoreLimits)
            : swapped;
    }

    // Without a list of its own (a v1 backup, one that could not be read yet, or a stale list, which is about another backup)
    // only the name of the archive speaks: "-partial" says that a file had to be left out (D-04).
    private static bool? CompletenessOf(ArchiveInspection inspection, StoredArchive archive)
    {
        if (!inspection.HasStaleManifest && inspection.Manifest is { } manifest)
        {
            return manifest.IsComplete;
        }

        return archive.Kind == ArchiveKind.Partial ? false : null;
    }

    private async Task<RestoreOutcome> SwapAsync(
        RestorePlan plan,
        string journalPath,
        Snapshot probe,
        BackupArchiveRef? safetyRef,
        ResolvedGame game,
        GameId gameId,
        bool liveExisted)
    {
        string target = plan.Target;
        CancellationToken none = CancellationToken.None;

        // Step 16: the live folder moves aside. A failure here is row R2 when the folder is still there: clean the staging
        // folder and the journal, and leave the live folder untouched (SaveFolderInUse).
        if (liveExisted)
        {
            try
            {
                await _files.MoveDirectoryAsync(target, plan.Old, none).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                OperationError error = OperationError.Of(ErrorCode.SaveFolderInUse, target).WithDetail(ex.Message);
                return await ApplyDecisionAsync(plan, journalPath, error).ConfigureAwait(false);
            }

            // Step 16a: a save written after the probe is in the aside folder now. The folders are row R3; the in-process
            // choice there is always PutOldBack, so the new bytes are moved back and never deleted.
            string? changed = await FirstChangeSinceProbeAsync(probe, plan.Old).ConfigureAwait(false);
            if (changed is not null)
            {
                OperationError error = OperationError.Of(ErrorCode.SavesChangedDuringRestore, target).WithDetail(changed);
                return await ApplyDecisionAsync(plan, journalPath, error).ConfigureAwait(false);
            }
        }

        // Step 17: the restored folder moves in. A failure is decided from the four folders, not by this method.
        try
        {
            await _files.MoveDirectoryAsync(plan.Staging, target, none).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            OperationError error = OperationError.Of(ErrorCode.SwapFailed, target).WithDetail(ex.Message);
            return await ApplyDecisionAsync(plan, journalPath, error).ConfigureAwait(false);
        }

        string? leftover = null;
        if (liveExisted)
        {
            // Step 17a: the old folder is deleted only when the safety copy provably holds every file in it.
            if (await IsCoveredAsync(plan, safetyRef, game, gameId).ConfigureAwait(false))
            {
                // Step 18: rename first, so a delete that fails half way never leaves a half-deleted save folder name behind.
                leftover = plan.Old;
                try
                {
                    await _files.MoveDirectoryAsync(plan.Old, plan.Trash, none).ConfigureAwait(false);
                    leftover = plan.Trash;
                    await _files.DeleteDirectoryAsync(plan.Trash, none).ConfigureAwait(false);
                    leftover = null;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // The saves are restored; what is left is reported as a leftover and never retried here (RST-12).
                }
            }
            else
            {
                leftover = plan.Old;
            }
        }

        // Step 19: the swap is settled. A journal that cannot be deleted is found by the next start, which finds nothing to repair.
        try
        {
            await _journals.DeleteAsync(journalPath, none).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Kept on purpose: recovery reads the folders, sees them settled and deletes it.
        }

        return RestoreOutcome.Restored(safetyRef, leftover, LeftoverFinder.FindSiblings(plan.Target, plan.RestoreId));
    }

    // Steps 1 to 7. A failure that leaves a journal behind is the only one that is not a plain Failed.
    private async Task<Result<Prepared>> PrepareAsync(RestoreRequest request, CancellationToken ct)
    {
        Result<ResolvedGame> resolved = GameResolution.Resolve(request.Catalog, request.Game, _paths, _catalogs);
        if (!resolved.IsSuccess)
        {
            return Result.Fail<Prepared>(resolved.Error!);
        }

        ResolvedGame game = resolved.Value!;
        if (string.IsNullOrWhiteSpace(game.BackupRoot) || game.ArchiveFolder is null || !_store.IsRootReachable(game.BackupRoot))
        {
            string template = request.Catalog.Data.BackupRootTemplate ?? string.Empty;
            return Result.Fail<Prepared>(OperationError.Of(
                ErrorCode.BackupRootUnavailable,
                game.BackupRoot ?? (string.IsNullOrWhiteSpace(template) ? request.Catalog.Path : template)));
        }

        // A volume root contains every backup that lives on it, so the overlap check below would report a layout
        // error and SaveFolderNoSibling would be unreachable. Refuse it here, before any question and before any write.
        if (IsVolumeRoot(game.SaveFolder))
        {
            return Result.Fail<Prepared>(OperationError.Of(ErrorCode.SaveFolderNoSibling, game.SaveFolder));
        }

        Result<string> disjoint = await _layout.RequireDisjointAsync(game.BackupRoot, game.LayoutGames, request.Game, ct).ConfigureAwait(false);
        if (!disjoint.IsSuccess)
        {
            return Result.Fail<Prepared>(disjoint.Error!);
        }

        string target = disjoint.Value!;
        string archivePath = request.Archive.FullPath;
        StoredArchive? listed = FindInArchiveFolder(game, request.Game, archivePath, out bool inFolder, out bool readable);
        if (!inFolder)
        {
            return Result.Fail<Prepared>(OperationError.Of(ErrorCode.ArchiveNotInBackupFolder, archivePath));
        }

        if (!readable)
        {
            return Result.Fail<Prepared>(OperationError.Of(ErrorCode.ArchiveUnreadable, archivePath));
        }

        if (listed is null)
        {
            return Result.Fail<Prepared>(OperationError.Of(ErrorCode.ArchiveNotFound, archivePath));
        }

        // Step 4. The canonical target is the only path the swap may use. A volume root has no sibling to stage in,
        // and a parent that is not a directory cannot hold one. Both stop before the question, with nothing created.
        OperationError? placement = UnplaceableTarget(target);
        if (placement is not null)
        {
            return Result.Fail<Prepared>(placement);
        }

        // Step 5. The record the caller passed is never trusted; the archive is inspected from the file.
        ArchiveInspection inspection = await _inspector.InspectAsync(listed.FullPath, request.Game, ct).ConfigureAwait(false);
        if (inspection.Verdict == InspectionVerdict.Refused)
        {
            return Result.Fail<Prepared>(inspection.Error!);
        }

        // Step 6: an interrupted restore that owns the target, or a journals folder nobody can read, refuses the restore.
        JournalBlock block = await _journals.CheckTargetAsync(target, ct).ConfigureAwait(false);
        if (block == JournalBlock.OpenJournal)
        {
            return Result.Fail<Prepared>(OperationError.Of(ErrorCode.RestoreInterrupted, target));
        }

        if (block == JournalBlock.CannotList)
        {
            return Result.Fail<Prepared>(OperationError.Of(ErrorCode.JournalFolderUnavailable, _journals.Folder));
        }

        // Step 7: when the newest save was written, for the question.
        WalkResult walk = await _saveFolders.WalkAsync(target, ct).ConfigureAwait(false);
        DateTime? newest = walk.Snapshot.Files.Count == 0 ? null : walk.Snapshot.Files.Max(file => file.LastWriteUtc);
        return Result.Ok(new Prepared(game, target, listed, inspection, newest));
    }

    // Step 4. Null or empty from GetDirectoryName is a volume root (no parent, so no sibling). Anything else whose parent
    // FolderObserver does not report Present cannot hold a staging sibling, and that is not a layout error.
    private static OperationError? UnplaceableTarget(string target)
    {
        if (IsVolumeRoot(target))
        {
            return OperationError.Of(ErrorCode.SaveFolderNoSibling, target);
        }

        string parent = Path.GetDirectoryName(target)!;
        return FolderObserver.Observe(parent) == FolderPresence.Present
            ? null
            : OperationError.Of(ErrorCode.SaveFolderParentMissing, target);
    }

    private static bool IsVolumeRoot(string path) => string.IsNullOrEmpty(Path.GetDirectoryName(path));

    // The archive is restorable when it is a file the listing returns; inFolder tells "not in this folder" from "not there".
    private StoredArchive? FindInArchiveFolder(ResolvedGame game, GameId gameId, string archivePath, out bool inFolder, out bool readable)
    {
        inFolder = false;
        readable = true;
        string full;
        string? parent;
        try
        {
            full = Path.GetFullPath(archivePath);
            parent = Path.GetDirectoryName(full);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }

        string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(game.ArchiveFolder!));
        if (parent is null || !WindowsPathComparer.Instance.Equals(Path.TrimEndingDirectorySeparator(parent), folder))
        {
            return null;
        }

        inFolder = true;
        ArchiveListing listing = _store.List(game.BackupRoot, gameId);
        readable = listing.Readable;
        return listing.Archives.FirstOrDefault(
            archive => WindowsPathComparer.Instance.Equals(Path.GetFullPath(archive.FullPath), full));
    }

    // Step 9: walk the target again after the answer and open every file for shared read. The walk is also the snapshot step 16a compares with.
    private async Task<(Snapshot Snapshot, EnsureBackupResult? Refusal)> ProbeAsync(string target, CancellationToken ct)
    {
        WalkResult walk = await _saveFolders.WalkAsync(target, ct).ConfigureAwait(false);
        Snapshot snapshot = walk.Snapshot;
        List<UnreadablePath> unreadable = [.. snapshot.Unreadable];
        foreach (FileEntry file in snapshot.Files)
        {
            try
            {
                Stream stream = await _files.OpenSharedReadAsync(AbsolutePath(snapshot.Root, file.RelativePath), ct).ConfigureAwait(false);
                await stream.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                unreadable.Add(new UnreadablePath(file.RelativePath, UnreadableClassifier.Classify(ex)));
            }
        }

        if (unreadable.Count == 0)
        {
            return (snapshot, null);
        }

        // The shape BackupEngine returns for an unreadable walk, so one caller maps the probe and EnsureBackup alike.
        string first = unreadable[0].RelativePath;
        string path = first == "." ? snapshot.Root : AbsolutePath(snapshot.Root, first);
        return (snapshot, EnsureBackupResult.Failed(OperationError.Of(ErrorCode.SaveFilesUnreadable, path), unreadable));
    }

    private static string AbsolutePath(string root, string relativePath) =>
        Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));

    // Step 16a: the first path that shows a save was added or changed since the probe, or null when the aside folder is covered.
    private async Task<string?> FirstChangeSinceProbeAsync(Snapshot probe, string asideFolder)
    {
        WalkResult walk = await _saveFolders.WalkAsync(asideFolder, CancellationToken.None).ConfigureAwait(false);
        Snapshot aside = walk.Snapshot;
        if (aside.Unreadable.Count > 0)
        {
            return aside.Unreadable[0].RelativePath;
        }

        DiffResult diff = Diff.Compare(probe, aside, DiffOptions.ManifestMetadata);

        // Added lists new files and new empty folders together; only a file is a save that could be lost.
        HashSet<string> files = new(aside.Files.Select(file => file.RelativePath), WindowsPathComparer.Instance);
        return diff.Added.FirstOrDefault(files.Contains) ?? (diff.Modified.Count > 0 ? diff.Modified[0].RelativePath : null);
    }

    // Step 17a: Covered only when every file of the old folder is in the safety copy by path, length and SHA-256.
    private async Task<bool> IsCoveredAsync(RestorePlan plan, BackupArchiveRef? safetyRef, ResolvedGame game, GameId gameId)
    {
        CancellationToken none = CancellationToken.None;
        if (safetyRef is null)
        {
            // Nothing to protect: the old folder may go only if it holds no file at all.
            Manifest empty = Manifest.Create(gameId.Value, game.Game.SaveDirTemplate, _clock.GetUtcNow().UtcDateTime, [], [], [], []);
            return await _asideCheck.CheckAsync(plan.Old, empty, none).ConfigureAwait(false) == AsideCoverage.Covered;
        }

        StoredArchive? stored = _store.List(game.BackupRoot, gameId).Archives.FirstOrDefault(
            archive => WindowsPathComparer.Instance.Equals(archive.FullPath, safetyRef.FullPath));
        if (stored is null)
        {
            return false;
        }

        Result<Manifest?> read = await _store.ReadManifestAsync(stored, none).ConfigureAwait(false);
        return read.IsSuccess
            && read.Value is { } safetyManifest
            && await _asideCheck.CheckAsync(plan.Old, safetyManifest, none).ConfigureAwait(false) == AsideCoverage.Covered;
    }

    // A swap failure takes the decision recovery would take on these four folders. MidSwap (R3) always puts the old
    // folder back in-process. A silent CleanStaging deletes the staging folder and the journal and never the target.
    // Every other prompted row, including LiveRecreatedMidSwap (R7), is left untouched with the journal kept.
    private async Task<RestoreOutcome> ApplyDecisionAsync(RestorePlan plan, string journalPath, OperationError settled)
    {
        RecoveryDecision decision = RestoreRecoveryTable.Decide(new RecoveryInput(
            JournalCondition.Valid,
            plan.LiveExistedBefore,
            FolderObserver.Observe(plan.Target),
            FolderObserver.Observe(plan.Old),
            FolderObserver.Observe(plan.Staging),
            FolderObserver.Observe(plan.Trash),
            SafetyArchiveState.NotChecked,
            AsideCoverage.NotChecked));

        if (decision.Row == RecoveryRow.MidSwap)
        {
            return await PutOldBackAsync(plan, journalPath, settled).ConfigureAwait(false);
        }

        if (decision.Silent == SilentAction.CleanStaging)
        {
            bool clean = await DiscardAsync(plan.Staging, [journalPath], CancellationToken.None).ConfigureAwait(false);
            return clean ? RestoreOutcome.Failed(settled) : RestoreOutcome.FailedPendingRecovery(settled);
        }

        // Left for recovery. The settled code says the saves were left untouched or were put back, and neither is known
        // here, so the caller gets the neutral SwapFailed; RecoveryPending tells it that recovery has work to do.
        OperationError pending = OperationError.Of(ErrorCode.SwapFailed, plan.Target);
        return RestoreOutcome.FailedPendingRecovery(settled.Detail is null ? pending : pending.WithDetail(settled.Detail));
    }

    // PutOldBack at R3: move the old folder back, delete the staging folder, delete the journal. A step that fails
    // keeps the journal; the old saves are never deleted on this path.
    private async Task<RestoreOutcome> PutOldBackAsync(RestorePlan plan, string journalPath, OperationError settled)
    {
        CancellationToken none = CancellationToken.None;
        try
        {
            await _files.MoveDirectoryAsync(plan.Old, plan.Target, none).ConfigureAwait(false);
            await _files.DeleteDirectoryAsync(plan.Staging, none).ConfigureAwait(false);
            await _journals.DeleteAsync(journalPath, none).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return RestoreOutcome.FailedPendingRecovery(OperationError.Of(ErrorCode.SwapFailed, plan.Target).WithDetail(ex.Message));
        }

        return RestoreOutcome.Failed(settled);
    }

    // A failure before the swap: staging and journal go, and the journal stays only when that cleanup itself fails.
    private async Task<RestoreOutcome> FailCleanAsync(Attempt attempt, OperationError error)
    {
        bool clean = await DiscardAsync(attempt.Staging, attempt.Journal, CancellationToken.None).ConfigureAwait(false);
        attempt.Staging = null;
        attempt.Journal = [];
        return clean ? RestoreOutcome.Failed(error) : RestoreOutcome.FailedPendingRecovery(error);
    }

    private async Task CleanUpAsync(Attempt attempt, CancellationToken token)
    {
        try
        {
            // Read by the Cancelled outcome, which Cancellable builds after this cleanup.
            attempt.CleanupFailed = !await DiscardAsync(attempt.Staging, attempt.Journal, token).ConfigureAwait(false);
        }
        finally
        {
            if (attempt.RestoreId is { } restoreId)
            {
                _active.Remove(restoreId);
            }
        }
    }

    // The staging folder first, the journal only when the folder is gone: a journal must not outlive the cleanup that failed.
    private async Task<bool> DiscardAsync(string? staging, IReadOnlyList<string> journals, CancellationToken token)
    {
        try
        {
            if (staging is not null)
            {
                await _files.DeleteDirectoryAsync(staging, token).ConfigureAwait(false);
            }

            foreach (string journal in journals)
            {
                await _journals.DeleteAsync(journal, token).ConfigureAwait(false);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private sealed record Prepared(ResolvedGame Game, string Target, StoredArchive Archive, ArchiveInspection Inspection, DateTime? LiveNewestWriteUtc);

    // What exists on disk that the cleanup of a cancelled or failed attempt must remove.
    private sealed class Attempt
    {
        public string? RestoreId { get; set; }

        public string? Staging { get; set; }

        public IReadOnlyList<string> Journal { get; set; } = [];

        public bool CleanupFailed { get; set; }
    }

    // EnsureBackup's own step markers would repeat the restore's, and its final report would end the whole restore early.
    private sealed class SafetyCopyRelay(IProgress<OperationProgress>? sink) : IProgress<OperationProgress>
    {
        public void Report(OperationProgress value)
        {
            if (sink is null || value.IsFinal || value.Phase is OperationPhase.Walking or OperationPhase.Publishing)
            {
                return;
            }

            sink.Report(value);
        }
    }

    private sealed class ExtractionReporter(ProgressThrottle throttle, OperationId id, long total) : IProgress<long>
    {
        public void Report(long value) => throttle.Report(new OperationProgress(id, OperationPhase.Extracting, value, total, false));
    }
}
