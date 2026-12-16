using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Restore;

/// <summary>What <see cref="RestoreRecovery.ScanAsync"/> found in the journals folder.</summary>
/// <param name="Readable">False when the folder exists but could not be listed, so "no journals" is never claimed of a folder nobody looked into.</param>
/// <param name="Entries">The journals recovery may act on. A restore still running in this process is left out.</param>
public sealed record RecoveryScan(bool Readable, IReadOnlyList<JournalEntry> Entries);

/// <summary>
/// One journal as recovery saw it: the table's inputs, the decision, and the display values Phase 7 shows without
/// opening the catalog (RST-07, D-07).
/// </summary>
/// <param name="Entry">The journal file.</param>
/// <param name="Facts">The inputs <see cref="RestoreRecoveryTable.Decide"/> read.</param>
/// <param name="Decision">That decision, including the silent action or the choices.</param>
/// <param name="OpenFolderPath">The folder "Open folder" shows: the save folder when it exists, otherwise its parent; the journals folder for an unreadable journal.</param>
/// <param name="SafetyArchivePath">The safety archive the journal names, or null when it names none.</param>
/// <param name="SafetyArchiveLength">The length of that file when it could be read, so a later execute can see that it changed.</param>
/// <param name="SafetyArchiveLastWriteUtc">The last-write time of that file, UTC, for the same reason.</param>
public sealed record RecoveryAssessment(
    JournalEntry Entry,
    RecoveryInput Facts,
    RecoveryDecision Decision,
    string OpenFolderPath,
    string? SafetyArchivePath,
    long? SafetyArchiveLength,
    DateTime? SafetyArchiveLastWriteUtc);

/// <summary>
/// Startup recovery (RST-07, RST-09). It reads the journal and the disk, asks <see cref="RestoreRecoveryTable"/> what
/// is allowed, and runs that action through <see cref="IFileOperations"/>. It never opens the catalog and never
/// resolves a save-folder template: the journal already recorded every path.
/// </summary>
/// <remarks>
/// The safety archive is verified only when <see cref="RestoreRecoveryTable.NeedsSafetyVerdict"/> says the verdict can
/// change the decision, and the aside folder is hashed only when <see cref="RestoreRecoveryTable.NeedsCoverage"/> says
/// so. An aside folder is deleted only when the archive is verified and the folder is covered by it, and the coverage
/// is computed again immediately before that delete. A restore whose id is in <see cref="ActiveRestores"/> is skipped
/// by the scan and refused by execute, so recovery never acts on a restore this process is still running.
/// </remarks>
public sealed class RestoreRecovery
{
    private readonly JournalStore _journals;
    private readonly IFileOperations _files;
    private readonly ArchiveStore _store;
    private readonly ActiveRestores _active;
    private readonly ArchiveVerifier _verifier;
    private readonly RestoreArchiveInspector _inspector;
    private readonly ExtractionVerifier _extraction;
    private readonly AsideCoverageCheck _aside;

    /// <summary>
    /// Builds the facade. <paramref name="saveFolders"/> is the engine's folder walker: coverage and the staging
    /// check read bytes through it and never ask it to resolve a template, which is why this type holds no catalog.
    /// </summary>
    internal RestoreRecovery(
        JournalStore journals,
        IFileOperations files,
        ArchiveStore store,
        TimeProvider clock,
        ActiveRestores active,
        SaveFolders saveFolders)
    {
        ArgumentNullException.ThrowIfNull(journals);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(active);
        ArgumentNullException.ThrowIfNull(saveFolders);
        _journals = journals;
        _files = files;
        _store = store;
        _active = active;
        _verifier = new ArchiveVerifier(files, clock);
        _inspector = new RestoreArchiveInspector(files, clock);
        Hasher hasher = new(files);
        _extraction = new ExtractionVerifier(saveFolders, hasher, files, clock);
        _aside = new AsideCoverageCheck(saveFolders, hasher);
    }

    /// <summary>Lists the journals recovery may act on. A restore id registered in <see cref="ActiveRestores"/> is omitted.</summary>
    public async Task<RecoveryScan> ScanAsync(CancellationToken ct)
    {
        JournalListing listing = await _journals.ListAsync(ct).ConfigureAwait(false);
        if (!listing.Readable)
        {
            return new RecoveryScan(false, []);
        }

        List<JournalEntry> entries = [];
        foreach (JournalEntry entry in listing.Entries)
        {
            if (!IsRunning(entry))
            {
                entries.Add(entry);
            }
        }

        return new RecoveryScan(true, entries);
    }

    /// <summary>
    /// Observes the four folders with <see cref="FolderObserver"/>, classifies the safety archive when the table says
    /// the verdict matters, hashes the aside folder when coverage matters, and returns the table's decision.
    /// </summary>
    /// <param name="entry">One journal from <see cref="ScanAsync"/>.</param>
    /// <param name="verifyBytes">Receives the payload bytes read while verifying the safety archive, or null.</param>
    /// <param name="ct">Cancels the verification or the coverage walk.</param>
    public async Task<RecoveryAssessment> AssessAsync(JournalEntry entry, IProgress<long>? verifyBytes, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (entry.Plan is not { } plan)
        {
            // An unreadable journal and an unpublished tmp have no folders to observe. Open folder is the journals folder (D-07).
            RecoveryInput bare = new(
                entry.Condition,
                false,
                FolderPresence.Absent,
                FolderPresence.Absent,
                FolderPresence.Absent,
                FolderPresence.Absent,
                SafetyArchiveState.NoSafetyArchive,
                AsideCoverage.NotChecked);
            return new RecoveryAssessment(entry, bare, RestoreRecoveryTable.Decide(bare), _journals.Folder, null, null, null);
        }

        (FolderPresence live, FolderPresence old, FolderPresence staging, FolderPresence trash) = Observe(plan);
        SafetyArchiveState safety = string.IsNullOrWhiteSpace(plan.SafetyArchivePath)
            ? SafetyArchiveState.NoSafetyArchive
            : SafetyArchiveState.NotChecked;
        RecoveryInput input = new(entry.Condition, plan.LiveExistedBefore, live, old, staging, trash, safety, AsideCoverage.NotChecked);

        Manifest? manifest = null;
        if (RestoreRecoveryTable.NeedsSafetyVerdict(input))
        {
            (safety, manifest) = await ClassifySafetyAsync(plan, verifyBytes, ct).ConfigureAwait(false);
            input = input with { Safety = safety };
        }

        if (RestoreRecoveryTable.NeedsCoverage(input) && manifest is not null)
        {
            string aside = old == FolderPresence.Present ? plan.Old : plan.Trash;
            AsideCoverage coverage = await _aside.CheckAsync(aside, manifest, ct).ConfigureAwait(false);
            input = input with { Coverage = coverage };
        }

        (long? length, DateTime? written) = Stamp(plan.SafetyArchivePath);
        string open = live == FolderPresence.Present ? plan.Target : ParentOf(plan.Target);
        return new RecoveryAssessment(entry, input, RestoreRecoveryTable.Decide(input), open, plan.SafetyArchivePath, length, written);
    }

    /// <summary>
    /// Runs <paramref name="choice"/>, or the decision's silent action when <paramref name="choice"/> is null.
    /// A choice the decision does not offer, or a null choice on a prompted decision, throws
    /// <see cref="ArgumentException"/>: that is a caller bug, not a disk state.
    /// </summary>
    /// <param name="shown">The assessment the caller showed. Any difference on the disk returns <see cref="RecoveryOutcome.StateChanged"/> with nothing written.</param>
    /// <param name="choice">The user's choice, or null to run the silent action.</param>
    /// <param name="bytes">Receives the bytes extracted when the action restores from the safety archive, or null.</param>
    /// <param name="ct">Cancels the action until the first folder move. From that move on the action finishes.</param>
    public async Task<RecoveryOutcome> ExecuteAsync(
        RecoveryAssessment shown,
        RecoveryChoice? choice,
        IProgress<long>? bytes,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(shown);
        if (choice is null)
        {
            if (shown.Decision.Silent is null)
            {
                throw new ArgumentException("The decision has no silent action to run.", nameof(choice));
            }
        }
        else if (!shown.Decision.Choices.Contains(choice.Value))
        {
            throw new ArgumentException("The choice is not one this decision offers.", nameof(choice));
        }

        Call call = new();
        if (ct.IsCancellationRequested)
        {
            return RecoveryOutcome.Cancelled();
        }

        if (IsRunning(shown.Entry))
        {
            return RecoveryOutcome.StateChanged();
        }

        if (ChangedSince(shown))
        {
            return RecoveryOutcome.StateChanged();
        }

        // An unreadable journal shows no folders, so ChangedSince cannot see it change. A lock that has gone since the
        // question means the file may hold a plan with real choices; deleting it now would throw them away.
        if (shown.Entry.Unreadable)
        {
            try
            {
                JournalListing now = await _journals.ListAsync(ct).ConfigureAwait(false);
                if (!now.Entries.Any(entry => entry.Unreadable && WindowsPathComparer.Instance.Equals(entry.Path, shown.Entry.Path)))
                {
                    return RecoveryOutcome.StateChanged();
                }
            }
            catch (OperationCanceledException)
            {
                return RecoveryOutcome.Cancelled();
            }
        }

        if (choice is null)
        {
            return shown.Decision.Silent switch
            {
                SilentAction.DiscardJournal or SilentAction.DeleteUnpublishedJournal => await DeleteJournalAsync(call, shown.Entry, ct).ConfigureAwait(false),
                SilentAction.CleanStaging => await CleanStagingAsync(call, shown, ct).ConfigureAwait(false),
                SilentAction.CleanLeftover => await CleanLeftoverAsync(call, shown, ct).ConfigureAwait(false),
                _ => throw new ArgumentException("The decision has no silent action to run.", nameof(choice)),
            };
        }

        return choice.Value switch
        {
            RecoveryChoice.KeepFolders => await DeleteJournalAsync(call, shown.Entry, ct).ConfigureAwait(false),
            RecoveryChoice.FinishRestore => await FinishRestoreAsync(call, shown, ct).ConfigureAwait(false),
            RecoveryChoice.PutOldBack => await PutOldBackAsync(call, shown, bytes, ct).ConfigureAwait(false),
            _ => throw new ArgumentOutOfRangeException(nameof(choice), choice, "The choice is not one this decision offers."),
        };
    }

    private async Task<RecoveryOutcome> CleanStagingAsync(Call call, RecoveryAssessment shown, CancellationToken ct)
    {
        RestorePlan plan = RequirePlan(shown.Entry);
        if (await TryDeleteDirectoryAsync(call, plan.Staging, shown.Entry, failureIsFatal: false, ct).ConfigureAwait(false) is { } failed)
        {
            return failed;
        }

        return await DeleteJournalAsync(call, shown.Entry, ct).ConfigureAwait(false);
    }

    private async Task<RecoveryOutcome> CleanLeftoverAsync(Call call, RecoveryAssessment shown, CancellationToken ct)
    {
        RestorePlan plan = RequirePlan(shown.Entry);
        if (shown.Decision.Row == RecoveryRow.TrashLeftAfterSwap)
        {
            if (await RecheckStopsAsync(call, plan.Trash, plan, shown.Entry, ct).ConfigureAwait(false) is { } stopped)
            {
                return stopped;
            }

            if (await TryDeleteDirectoryAsync(call, plan.Trash, shown.Entry, failureIsFatal: false, ct).ConfigureAwait(false) is { } failed)
            {
                return failed;
            }

            return await DeleteJournalAsync(call, shown.Entry, ct).ConfigureAwait(false);
        }

        if (await RecheckStopsAsync(call, plan.Old, plan, shown.Entry, ct).ConfigureAwait(false) is { } stop)
        {
            return stop;
        }

        if (await RenameToTrashAsync(call, plan, shown.Entry, ct).ConfigureAwait(false) is { } moved)
        {
            return moved;
        }

        if (await TryDeleteDirectoryAsync(call, plan.Trash, shown.Entry, failureIsFatal: false, ct).ConfigureAwait(false) is { } deleted)
        {
            return deleted;
        }

        return await DeleteJournalAsync(call, shown.Entry, ct).ConfigureAwait(false);
    }

    private async Task<RecoveryOutcome> FinishRestoreAsync(Call call, RecoveryAssessment shown, CancellationToken ct)
    {
        RestorePlan plan = RequirePlan(shown.Entry);
        if (await CheckStagingAsync(call, plan, shown.Entry, ct).ConfigureAwait(false) is { } staging)
        {
            return staging;
        }

        // Covered deletes the old folder; every other coverage moves the new saves in and keeps the old folder (round 5).
        if (shown.Facts.Coverage == AsideCoverage.Covered)
        {
            if (await RecheckStopsAsync(call, plan.Old, plan, shown.Entry, ct).ConfigureAwait(false) is { } stopped)
            {
                return stopped;
            }

            if (await TryMoveAsync(call, plan.Staging, plan.Target, shown.Entry, ct).ConfigureAwait(false) is { } moveIn)
            {
                return moveIn;
            }

            if (await RenameToTrashAsync(call, plan, shown.Entry, ct).ConfigureAwait(false) is { } aside)
            {
                return aside;
            }

            if (await TryDeleteDirectoryAsync(call, plan.Trash, shown.Entry, failureIsFatal: false, ct).ConfigureAwait(false) is { } deleted)
            {
                return deleted;
            }

            return await DeleteJournalAsync(call, shown.Entry, ct).ConfigureAwait(false);
        }

        if (await TryMoveAsync(call, plan.Staging, plan.Target, shown.Entry, ct).ConfigureAwait(false) is { } moved)
        {
            return moved;
        }

        call.Leftover = plan.Old;
        return await DeleteJournalAsync(call, shown.Entry, ct).ConfigureAwait(false);
    }

    private async Task<RecoveryOutcome> PutOldBackAsync(Call call, RecoveryAssessment shown, IProgress<long>? bytes, CancellationToken ct)
    {
        RestorePlan plan = RequirePlan(shown.Entry);
        if (shown.Decision.PutOldBackFrom == PutOldBackSource.SafetyArchive)
        {
            return await PutOldBackFromArchiveAsync(call, shown, plan, bytes, ct).ConfigureAwait(false);
        }

        if (await TryMoveAsync(call, plan.Old, plan.Target, shown.Entry, ct).ConfigureAwait(false) is { } moved)
        {
            return moved;
        }

        if (shown.Decision.Row == RecoveryRow.MidSwap
            && await TryDeleteDirectoryAsync(call, plan.Staging, shown.Entry, failureIsFatal: false, ct).ConfigureAwait(false) is { } deleted)
        {
            return deleted;
        }

        return await DeleteJournalAsync(call, shown.Entry, ct).ConfigureAwait(false);
    }

    private async Task<RecoveryOutcome> PutOldBackFromArchiveAsync(
        Call call,
        RecoveryAssessment shown,
        RestorePlan plan,
        IProgress<long>? bytes,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(plan.SafetyArchivePath))
        {
            return RecoveryOutcome.Failed(OperationError.Of(ErrorCode.VerificationFailed, plan.Target));
        }

        // A partial staging folder from an earlier attempt is never trusted. Deleting it is not yet a folder move.
        if (await TryDeleteDirectoryAsync(call, plan.Staging, shown.Entry, failureIsFatal: true, ct).ConfigureAwait(false) is { } cleared)
        {
            return cleared;
        }

        ArchiveInspection inspection;
        try
        {
            inspection = await _inspector.InspectAsync(plan.SafetyArchivePath, plan.Game, StepToken(call, ct)).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!call.Committed)
        {
            return RecoveryOutcome.Cancelled();
        }

        if (inspection.Verdict != InspectionVerdict.Usable || inspection.Plan is null)
        {
            return RecoveryOutcome.Failed(inspection.Error ?? OperationError.Of(ErrorCode.VerificationFailed, plan.SafetyArchivePath));
        }

        if (await TryExtractAsync(call, plan.SafetyArchivePath, plan.Staging, inspection.Plan, bytes, shown.Entry, ct).ConfigureAwait(false) is { } extracted)
        {
            return extracted;
        }

        RecoveryOutcome? verified = await VerifyStagingAsync(call, plan.Staging, plan.SafetyArchivePath, inspection, ct).ConfigureAwait(false);
        if (verified is not null)
        {
            return verified;
        }

        if (await TryMoveAsync(call, plan.Staging, plan.Target, shown.Entry, ct).ConfigureAwait(false) is { } moved)
        {
            return moved;
        }

        // The trash is deleted last (round 6). Until the move-in it may be the only local copy.
        if (shown.Decision.Row == RecoveryRow.TrashAlone)
        {
            AsideCoverage again = await RecheckAfterMoveAsync(plan.Trash, plan).ConfigureAwait(false);
            if (again != AsideCoverage.Covered)
            {
                call.Leftover = plan.Trash;
            }
            else if (await TryDeleteDirectoryAsync(call, plan.Trash, shown.Entry, failureIsFatal: false, ct).ConfigureAwait(false) is { } deleted)
            {
                return deleted;
            }
        }

        return await DeleteJournalAsync(call, shown.Entry, ct).ConfigureAwait(false);
    }

    private async Task<RecoveryOutcome?> CheckStagingAsync(Call call, RestorePlan plan, JournalEntry entry, CancellationToken ct)
    {
        if (Guard(call, entry, ct) is { } guard)
        {
            return guard;
        }

        ArchiveInspection inspection;
        try
        {
            inspection = await _inspector.InspectAsync(plan.ArchivePath, plan.Game, StepToken(call, ct)).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!call.Committed)
        {
            return RecoveryOutcome.Cancelled();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return VerificationFailed(plan.Staging, ex);
        }

        if (inspection.Verdict != InspectionVerdict.Usable || inspection.Plan is null)
        {
            return RecoveryOutcome.Failed(inspection.Error ?? OperationError.Of(ErrorCode.VerificationFailed, plan.Staging));
        }

        return await VerifyStagingAsync(call, plan.Staging, plan.ArchivePath, inspection, ct).ConfigureAwait(false);
    }

    private async Task<RecoveryOutcome?> VerifyStagingAsync(Call call, string staging, string archivePath, ArchiveInspection inspection, CancellationToken ct)
    {
        try
        {
            Result<bool> verified = inspection.Manifest is not null
                ? await _extraction.VerifyAsync(staging, inspection.Manifest, StepToken(call, ct)).ConfigureAwait(false)
                : await _extraction.VerifyLegacyAsync(staging, archivePath, StepToken(call, ct)).ConfigureAwait(false);
            return verified.IsSuccess ? null : RecoveryOutcome.Failed(verified.Error!);
        }
        catch (OperationCanceledException) when (!call.Committed)
        {
            return RecoveryOutcome.Cancelled();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return VerificationFailed(staging, ex);
        }
    }

    /// <summary>
    /// The aside re-check before the first mutation. Anything but Covered stops with no write; a cancel stops the same way.
    /// </summary>
    private async Task<RecoveryOutcome?> RecheckStopsAsync(Call call, string folder, RestorePlan plan, JournalEntry entry, CancellationToken ct)
    {
        if (Guard(call, entry, ct) is { } guard)
        {
            return guard;
        }

        try
        {
            AsideCoverage again = await RecheckAsync(folder, plan.SafetyArchivePath, plan.Game, StepToken(call, ct)).ConfigureAwait(false);
            return again == AsideCoverage.Covered ? null : RecoveryOutcome.StateChanged();
        }
        catch (OperationCanceledException) when (!call.Committed)
        {
            return RecoveryOutcome.Cancelled();
        }
    }

    /// <summary>The R10 re-check, after the move-in. A cancel is ignored: the move already committed the action.</summary>
    private async Task<AsideCoverage> RecheckAfterMoveAsync(string folder, RestorePlan plan)
    {
        try
        {
            return await RecheckAsync(folder, plan.SafetyArchivePath, plan.Game, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            return AsideCoverage.NotChecked;
        }
    }

    private async Task<AsideCoverage> RecheckAsync(string folder, string? archivePath, GameId game, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(archivePath))
        {
            return AsideCoverage.NotChecked;
        }

        Result<VerifiedArchive> verified = await _verifier.VerifyAsync(archivePath, null, ct).ConfigureAwait(false);
        if (!verified.IsSuccess || verified.Value?.Manifest is null)
        {
            return AsideCoverage.NotChecked;
        }

        if (!string.Equals(verified.Value.Manifest.GameId, game.Value, StringComparison.Ordinal))
        {
            return AsideCoverage.NotCovered;
        }

        return await _aside.CheckAsync(folder, verified.Value.Manifest, ct).ConfigureAwait(false);
    }

    private async Task<(SafetyArchiveState State, Manifest? Manifest)> ClassifySafetyAsync(
        RestorePlan plan,
        IProgress<long>? bytes,
        CancellationToken ct)
    {
        string path = plan.SafetyArchivePath!;
        if (!_store.IsRootReachable(plan.BackupRoot))
        {
            return (SafetyArchiveState.VolumeNotFound, null);
        }

        Result<VerifiedArchive> verified = await _verifier.VerifyAsync(path, bytes, ct).ConfigureAwait(false);
        if (!verified.IsSuccess)
        {
            return (MapSafetyFailure(verified.Error!), null);
        }

        Manifest? manifest = verified.Value!.Manifest;
        if (manifest is not null && !string.Equals(manifest.GameId, plan.Game.Value, StringComparison.Ordinal))
        {
            return (SafetyArchiveState.Corrupt, null);
        }

        return (SafetyArchiveState.Verified, manifest);
    }

    private static SafetyArchiveState MapSafetyFailure(OperationError error) => error.Code switch
    {
        ErrorCode.ArchiveNotFound => SafetyArchiveState.Missing,
        ErrorCode.ArchiveLocked or ErrorCode.ArchiveCloudUnavailable or ErrorCode.ArchiveUnreadable => SafetyArchiveState.Unavailable,
        _ => SafetyArchiveState.Corrupt,
    };

    private static bool ChangedSince(RecoveryAssessment shown)
    {
        if (shown.Entry.Plan is not { } plan)
        {
            return false;
        }

        (FolderPresence live, FolderPresence old, FolderPresence staging, FolderPresence trash) = Observe(plan);
        if (live != shown.Facts.Live || old != shown.Facts.Old || staging != shown.Facts.New || trash != shown.Facts.Trash)
        {
            return true;
        }

        (long? length, DateTime? written) = Stamp(shown.SafetyArchivePath);
        return length != shown.SafetyArchiveLength || written != shown.SafetyArchiveLastWriteUtc;
    }

    /// <summary>
    /// Renames the old folder to the trash name once the restored saves are in place. A failed rename is not a failed
    /// action (05-01, RST-12): the journal goes and the old folder is the leftover, so no lock on it can keep refusing
    /// restores of the game. A non-null result ends the action.
    /// </summary>
    private async Task<RecoveryOutcome?> RenameToTrashAsync(Call call, RestorePlan plan, JournalEntry entry, CancellationToken ct)
    {
        if (await TryMoveAsync(call, plan.Old, plan.Trash, entry, ct).ConfigureAwait(false) is not { } stopped)
        {
            return null;
        }

        // Only the failed move itself; a cancel or a running restore stops with the journal kept.
        if (stopped is not RecoveryFailed)
        {
            return stopped;
        }

        call.Leftover = plan.Old;
        return await DeleteJournalAsync(call, entry, ct).ConfigureAwait(false);
    }

    private async Task<RecoveryOutcome?> TryMoveAsync(Call call, string source, string target, JournalEntry entry, CancellationToken ct)
    {
        if (Guard(call, entry, ct) is { } guard)
        {
            return guard;
        }

        try
        {
            // The move itself is not cancelled: from this call on the action finishes (RST-13's rule, applied to recovery).
            await _files.MoveDirectoryAsync(source, target, CancellationToken.None).ConfigureAwait(false);
            call.Committed = true;
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return IoFailed(source, ex);
        }
    }

    private async Task<RecoveryOutcome?> TryDeleteDirectoryAsync(Call call, string path, JournalEntry entry, bool failureIsFatal, CancellationToken ct)
    {
        if (Guard(call, entry, ct) is { } guard)
        {
            return guard;
        }

        // FolderObserver, never Directory.Exists: access denied and a file at the path are Unknown, not
        // absent. Claiming "already gone" would let the caller delete the journal while the folder stays.
        FolderPresence presence = FolderObserver.Observe(path);
        if (presence == FolderPresence.Absent)
        {
            return null;
        }

        if (presence == FolderPresence.Unknown)
        {
            if (failureIsFatal)
            {
                return RecoveryOutcome.Failed(OperationError.Of(ErrorCode.WriteFailed, path));
            }

            call.Leftover = path;
            return null;
        }

        try
        {
            await _files.DeleteDirectoryAsync(path, StepToken(call, ct)).ConfigureAwait(false);
            return null;
        }
        catch (OperationCanceledException) when (!call.Committed)
        {
            return RecoveryOutcome.Cancelled();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (failureIsFatal)
            {
                return IoFailed(path, ex);
            }

            call.Leftover = path;
            return null;
        }
    }

    private async Task<RecoveryOutcome?> TryExtractAsync(
        Call call,
        string archive,
        string destination,
        ExtractionPlan plan,
        IProgress<long>? bytes,
        JournalEntry entry,
        CancellationToken ct)
    {
        if (Guard(call, entry, ct) is { } guard)
        {
            return guard;
        }

        try
        {
            await _files.ExtractArchiveAsync(archive, destination, plan, bytes, StepToken(call, ct)).ConfigureAwait(false);
            return null;
        }
        catch (OperationCanceledException) when (!call.Committed)
        {
            return RecoveryOutcome.Cancelled();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return IoFailed(archive, ex);
        }
    }

    private async Task<RecoveryOutcome> DeleteJournalAsync(Call call, JournalEntry entry, CancellationToken ct)
    {
        if (Guard(call, entry, ct) is { } guard)
        {
            return guard;
        }

        try
        {
            await _journals.DeleteAsync(entry.Path, StepToken(call, ct)).ConfigureAwait(false);
            return RecoveryOutcome.Completed(call.Leftover);
        }
        catch (OperationCanceledException) when (!call.Committed)
        {
            return RecoveryOutcome.Cancelled();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return IoFailed(entry.Path, ex);
        }
    }

    private RecoveryOutcome? Guard(Call call, JournalEntry entry, CancellationToken ct)
    {
        if (call.Committed)
        {
            return null;
        }

        if (IsRunning(entry))
        {
            return RecoveryOutcome.StateChanged();
        }

        return ct.IsCancellationRequested ? RecoveryOutcome.Cancelled() : null;
    }

    private static CancellationToken StepToken(Call call, CancellationToken ct) => call.Committed ? CancellationToken.None : ct;

    private bool IsRunning(JournalEntry entry)
    {
        string? id = entry.Plan?.RestoreId ?? RestoreIdFromFileName(entry.Path);
        return id is not null && _active.Contains(id);
    }

    private static string? RestoreIdFromFileName(string path)
    {
        string name = Path.GetFileName(path);
        const string tmp = ".json.tmp";
        const string json = ".json";
        if (name.EndsWith(tmp, StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^tmp.Length];
        }
        else if (name.EndsWith(json, StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^json.Length];
        }
        else
        {
            return null;
        }

        return name.Length == 0 ? null : name;
    }

    // What one execute has done so far. Per call, because the facade is one shared instance.
    private sealed class Call
    {
        public bool Committed { get; set; }

        public string? Leftover { get; set; }
    }

    private static (FolderPresence Live, FolderPresence Old, FolderPresence Staging, FolderPresence Trash) Observe(RestorePlan plan) =>
        (FolderObserver.Observe(plan.Target), FolderObserver.Observe(plan.Old), FolderObserver.Observe(plan.Staging), FolderObserver.Observe(plan.Trash));

    private static (long? Length, DateTime? Written) Stamp(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return (null, null);
        }

        try
        {
            FileInfo info = new(path);
            return info.Exists ? (info.Length, File.GetLastWriteTimeUtc(path)) : (null, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (null, null);
        }
    }

    private static string ParentOf(string path)
    {
        string? parent = Path.GetDirectoryName(path);
        return string.IsNullOrEmpty(parent) ? path : parent;
    }

    private static RestorePlan RequirePlan(JournalEntry entry) =>
        entry.Plan ?? throw new InvalidOperationException("The journal has no plan, so recovery has no folders to act on.");

    private static RecoveryOutcome IoFailed(string path, Exception ex) =>
        RecoveryOutcome.Failed(OperationError.Of(ErrorCode.WriteFailed, path).WithDetail(ex.Message));

    private static RecoveryOutcome VerificationFailed(string path, Exception ex) =>
        RecoveryOutcome.Failed(OperationError.Of(ErrorCode.VerificationFailed, path).WithDetail(ex.Message));
}
