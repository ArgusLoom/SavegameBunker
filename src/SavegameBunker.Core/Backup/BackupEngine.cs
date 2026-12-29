using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// <see cref="IBackupEngine"/>: makes sure a game's save folder is on the backup volume by writing a new,
/// verified archive (BAK-03, BAK-05, BAK-08). The one function behind the Backup button and, in Phase 5, the
/// restore safety copy (C4, OD13).
/// </summary>
/// <remarks>
/// The order of <see cref="EnsureBackupAsync"/> is load-bearing; it is what makes "no partial archive, no
/// replaced archive" true, so no step may move:
/// <list type="number">
/// <item><description>Resolve the game. A path failure is returned as it is.</description></item>
/// <item><description>Resolve the backup root; none, or one that does not expand, is <c>BackupRootUnavailable</c>.</description></item>
/// <item><description>The overlap check (CAT-03). Nothing has touched the disk before it, and an Overlap or an Unknown verdict stops the call.</description></item>
/// <item><description>Sweep stale <c>*.zip.tmp</c> staging files from the game's own archive folder, if it exists.</description></item>
/// <item><description>Walk the canonical save folder. Missing, empty and unreadable are decided here (BAK-08); only now is anything created.</description></item>
/// <item><description>Reuse (BAK-06, OD8): when the request allows it, return the newest archive if it provably holds these saves; see below.</description></item>
/// <item><description>Create the archive folder; a root that cannot be written is <c>BackupRootUnavailable</c>.</description></item>
/// <item><description>Write a staging archive whose manifest is built from the packed bytes (BAK-02).</description></item>
/// <item><description>Verify the staging archive; a failure deletes it and publishes nothing (BAK-04).</description></item>
/// <item><description>Only now read the clock for the name (BHV-BACKUP-023), then publish without replacing: a taken name moves on to <c>-1</c> to <c>-100</c> (BHV-BACKUP-022).</description></item>
/// </list>
/// A cancellation and any failure after the staging file exists delete it under
/// <see cref="CancellationToken.None"/>; the next run sweeps whatever a crash left. Concurrent engine work is
/// serialised by <c>OperationQueue</c> and the single-instance guard (OD14), so no state is shared between calls.
/// <para>
/// The reuse decision (BAK-06, OD8, OD18) is <see cref="TryReuseAsync"/>. Decision D-R1: the candidate is the
/// newest archive in the listing, and only if it is a complete v2 archive with a parsed name. An older complete
/// archive behind a newer <c>-partial</c> one is not reused, because that would leave the newest archive
/// partial and status would keep saying so; writing a new complete archive ends that state. Every "no" falls
/// through to the create path, so a doubt always costs one new archive and never a wrong "already backed up".
/// Live hashing comes before the archive's re-verification because it is the cheaper abort: a changed save is
/// found by reading the saves, and only a game that is unchanged pays for reading the whole archive. A manifest
/// that matches the saves over a corrupt payload is therefore never reused and never deleted (acceptance case 1).
/// </para>
/// </remarks>
public sealed class BackupEngine : IBackupEngine
{
    // The bare name and then -1 to -100, as v1 tried them; the 101st taken name is RenameLimitReached.
    private const int MaxCollisionSequence = 100;

    private readonly CatalogService _catalogs;
    private readonly PathResolver _paths;
    private readonly LayoutChecker _layout;
    private readonly SaveFolders _saveFolders;
    private readonly ArchiveStore _store;
    private readonly IFileOperations _files;
    private readonly TimeProvider _clock;
    private readonly ArchiveWriter _writer;
    private readonly ArchiveVerifier _verifier;
    private readonly Hasher _hasher;
    private readonly ProvenEqualCache _provenEqual;

    internal BackupEngine(
        CatalogService catalogs,
        PathResolver paths,
        LayoutChecker layout,
        SaveFolders saveFolders,
        ArchiveStore store,
        IFileOperations files,
        TimeProvider clock,
        ProvenEqualCache provenEqual)
    {
        _catalogs = catalogs;
        _paths = paths;
        _layout = layout;
        _saveFolders = saveFolders;
        _store = store;
        _files = files;
        _clock = clock;
        _writer = new ArchiveWriter(files, clock);
        _verifier = new ArchiveVerifier(files, clock);
        _hasher = new Hasher(files);
        _provenEqual = provenEqual;
    }

    // The producer-side throttle (CONT-07, decision D-P1): at most one report per 100 ms, plus one per sixteenth of a
    // phase's bytes, so a pack that finishes in a blink still shows a bar that moves and a phase costs about 20 reports.
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(100);
    private const int ProgressStepsPerPhase = 16;

    /// <summary>What a result is measured against; only a test lowers it, so it needs no 100,000 files.</summary>
    internal RestoreLimits Limits { get; set; } = RestoreLimits.Applied;

    // Backup never refuses or asks: an archive over a limit is written like any other, and only its result says so.
    private RestoreLimits? OverLimits(Manifest manifest) => Limits.AreExceededBy(manifest) ? Limits : null;

    /// <inheritdoc />
    public Task<EnsureBackupResult> EnsureBackupAsync(
        EnsureBackupRequest request,
        IProgress<OperationProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        StagingAttempt attempt = new();
        ProgressThrottle throttle = new(progress, _clock, ProgressInterval, ProgressStepsPerPhase);
        return Cancellable.RunAsync<EnsureBackupResult>(
            token => CreateAsync(request, attempt, throttle, token),
            EnsureBackupResult.Cancelled,
            token => DeleteStagingAsync(attempt, token),
            cancellationToken);
    }

    private async Task<EnsureBackupResult> CreateAsync(EnsureBackupRequest request, StagingAttempt attempt, ProgressThrottle throttle, CancellationToken ct)
    {
        Result<ResolvedGame> resolved = GameResolution.Resolve(request.Catalog, request.Game, _paths, _catalogs);
        if (!resolved.IsSuccess)
        {
            return EnsureBackupResult.Failed(resolved.Error!);
        }

        ResolvedGame game = resolved.Value!;
        if (game.BackupRoot is null || game.ArchiveFolder is null)
        {
            string template = request.Catalog.Data.BackupRootTemplate ?? string.Empty;
            return EnsureBackupResult.Failed(OperationError.Of(
                ErrorCode.BackupRootUnavailable,
                string.IsNullOrWhiteSpace(template) ? request.Catalog.Path : template));
        }

        Result<string> disjoint = await _layout.RequireDisjointAsync(game.BackupRoot, game.LayoutGames, request.Game, ct).ConfigureAwait(false);
        if (!disjoint.IsSuccess)
        {
            return EnsureBackupResult.Failed(disjoint.Error!);
        }

        string saveFolder = disjoint.Value!;
        try
        {
            return await WriteAsync(request, game, saveFolder, attempt, throttle, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Anything below this point that reaches here has no case of its own; it is a write that did not finish.
            return EnsureBackupResult.Failed(OperationError.Of(ErrorCode.WriteFailed, game.ArchiveFolder).WithDetail(ex.Message));
        }
    }

    private async Task<EnsureBackupResult> WriteAsync(
        EnsureBackupRequest request,
        ResolvedGame game,
        string saveFolder,
        StagingAttempt attempt,
        ProgressThrottle throttle,
        CancellationToken ct)
    {
        OperationId id = request.Operation;
        string root = game.BackupRoot!;
        string archiveFolder = game.ArchiveFolder!;
        await _store.SweepStagingAsync(archiveFolder, ct).ConfigureAwait(false);

        throttle.Report(new OperationProgress(id, OperationPhase.Walking, 0, 0, false));
        WalkResult walk = await _saveFolders.WalkAsync(saveFolder, ct).ConfigureAwait(false);
        Snapshot snapshot = walk.Snapshot;
        if (snapshot.Presence == Presence.Missing)
        {
            return EnsureBackupResult.NothingToProtect(NothingToProtectReason.SaveFolderMissing, walk.Notes);
        }

        if (snapshot.IsProvablyEmpty)
        {
            return EnsureBackupResult.NothingToProtect(NothingToProtectReason.SaveFolderEmpty, walk.Notes);
        }

        if (snapshot.Files.Count == 0)
        {
            // Something could not be read and nothing could: never "nothing to protect" (BAK-08).
            bool rootUnreadable = snapshot.Unreadable.Any(path => path.RelativePath == ".");
            return EnsureBackupResult.Failed(
                OperationError.Of(rootUnreadable ? ErrorCode.SaveFolderUnreadable : ErrorCode.AllUnreadable, saveFolder),
                snapshot.Unreadable);
        }

        if (!request.Options.AllowPartial && snapshot.Unreadable.Count > 0)
        {
            // The caller accepts no incomplete archive (OD20): stop before anything is written, naming the file.
            return Unreadable(snapshot.Root, snapshot.Unreadable);
        }

        if (request.Options.AllowReuse && snapshot.Unreadable.Count == 0)
        {
            EnsureBackupResult? reused = await TryReuseAsync(request, root, saveFolder, walk, throttle, ct).ConfigureAwait(false);
            if (reused is not null)
            {
                return reused;
            }
        }

        try
        {
            await _files.CreateDirectoryAsync(archiveFolder, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return EnsureBackupResult.Failed(OperationError.Of(ErrorCode.BackupRootUnavailable, root).WithDetail(ex.Message));
        }

        long walkedBytes = snapshot.Files.Sum(file => file.Length);
        StagingResult staged = await _writer.WriteStagingAsync(
            archiveFolder,
            walk,
            request.Game.Value,
            game.Game.SaveDirTemplate,
            new BytesReporter(throttle, id, OperationPhase.Packing, walkedBytes),
            ct).ConfigureAwait(false);
        switch (staged)
        {
            case StagingResult.AllUnreadable all:
                return EnsureBackupResult.Failed(OperationError.Of(ErrorCode.AllUnreadable, saveFolder), all.Skipped);
            case StagingResult.Failed failed:
                return EnsureBackupResult.Failed(failed.Error);
        }

        StagingResult.Written written = (StagingResult.Written)staged;
        attempt.StagingPath = written.StagingPath;
        Manifest manifest = written.Manifest;
        long payload = manifest.Files.Sum(file => file.Length);

        // The producer states the end of the phase; the throttle never guesses it from the byte counts.
        throttle.ReportPhaseEnd(new OperationProgress(id, OperationPhase.Packing, payload, walkedBytes, false));
        List<UnreadablePath> unreadable = UnreadableOf(snapshot, manifest);
        if (!request.Options.AllowPartial && unreadable.Count > 0)
        {
            return Unreadable(snapshot.Root, unreadable);
        }

        throttle.Report(new OperationProgress(id, OperationPhase.Verifying, 0, payload, false));
        Result<VerifiedArchive> verified = await _verifier.VerifyAsync(
            written.StagingPath,
            new BytesReporter(throttle, id, OperationPhase.Verifying, payload),
            ct).ConfigureAwait(false);
        if (!verified.IsSuccess)
        {
            // The staging file has a name the user never saw, so the failure names the game's archive folder and keeps the
            // verifier's own code (locked, corrupt, unreadable) for the view to word.
            return EnsureBackupResult.Failed(OperationError.Of(ErrorCode.VerificationFailed, archiveFolder)
                .WithCause(verified.Error!.Code)
                .WithDetail(verified.Error.Detail ?? verified.Error.Code.ToString()));
        }

        throttle.ReportPhaseEnd(new OperationProgress(id, OperationPhase.Verifying, payload, payload, false));

        // The name is taken now, after the write and the verification, so a long backup never carries a stamp
        // older than the files it holds (BHV-BACKUP-023).
        ArchiveName name = ArchiveName.ForBackup(_clock.GetLocalNow(), manifest.IsComplete ? ArchiveKind.Complete : ArchiveKind.Partial);
        EnsureBackupResult published = await PublishAsync(request.Game, archiveFolder, name, written.StagingPath, unreadable, walk.Notes, OverLimits(manifest), attempt, ct).ConfigureAwait(false);
        if (attempt.StagingPath is null)
        {
            // The producer says this is the end: the archive is in place (never inferred from byte counts).
            throttle.Report(new OperationProgress(id, OperationPhase.Publishing, payload, payload, true));
        }

        return published;
    }

    /// <summary>
    /// Returns <see cref="EnsureBackupResult.Reused(BackupArchiveRef, IReadOnlyList{BackupNote}, RestoreLimits?)"/> when the newest
    /// archive provably holds the saves as they are now, and null in every other case (BAK-06, OD8, OD18, D-R1).
    /// </summary>
    /// <remarks>
    /// Seven steps, each of which can only answer "no, write a new archive": the newest archive, its manifest (which must
    /// fit the archive: a v1 backup with a stale list is never reused, D-04), a
    /// metadata check that can only prove "changed" and reads no live file, SHA-256 of every live file with the
    /// manifest's hashes as the expected map (the first mismatch stops it), a content comparison, and a full
    /// re-verification of the archive's payload. Metadata never proves "unchanged"; only content does (OD18). The
    /// archive is never deleted here, whatever its state (acceptance case 1).
    /// </remarks>
    private async Task<EnsureBackupResult?> TryReuseAsync(
        EnsureBackupRequest request,
        string root,
        string saveFolder,
        WalkResult walk,
        ProgressThrottle throttle,
        CancellationToken ct)
    {
        ArchiveListing listing = _store.List(root, request.Game);
        if (!listing.Readable || listing.Archives.Count == 0)
        {
            return null;
        }

        // D-R1: the newest archive only, and only a complete v2 one with a name this app wrote.
        StoredArchive candidate = listing.Archives[0];
        if (candidate.Name is not { } name || candidate.Kind != ArchiveKind.Complete || candidate.IsLegacySafetyCopy)
        {
            return null;
        }

        Result<Manifest?> read = await _store.ReadFittingManifestAsync(candidate, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (read.Value is not { IsComplete: true } manifest)
        {
            return null;
        }

        // Added, removed or resized files and empty folders prove "changed" with no live file read.
        Snapshot baseline = manifest.ToSnapshot(saveFolder);
        DiffOptions pathsAndLengths = new(DiffLevel.Metadata, TimeSpan.MaxValue);
        if (!Diff.Compare(baseline, walk.Snapshot, pathsAndLengths).IsEqual)
        {
            return null;
        }

        OperationId id = request.Operation;
        long liveBytes = walk.Snapshot.Files.Sum(file => file.Length);
        Dictionary<string, string> expected = manifest.Files.ToDictionary(file => file.Path, file => file.Sha256, WindowsPathComparer.Instance);
        throttle.Report(new OperationProgress(id, OperationPhase.Hashing, 0, liveBytes, false));
        HashResult hashed = await _hasher.FillAsync(
            walk.Snapshot,
            expected,
            new BytesReporter(throttle, id, OperationPhase.Hashing, liveBytes),
            ct).ConfigureAwait(false);
        if (hashed.Filled is null || !Diff.Compare(baseline, hashed.Filled, DiffOptions.ContentExact).IsEqual)
        {
            return null;
        }

        throttle.ReportPhaseEnd(new OperationProgress(id, OperationPhase.Hashing, liveBytes, liveBytes, false));

        // The manifest is a claim until the payload is read back: only now is the archive worth its read.
        long payload = manifest.Files.Sum(file => file.Length);
        throttle.Report(new OperationProgress(id, OperationPhase.Verifying, 0, payload, false));
        Result<VerifiedArchive> verified = await _verifier.VerifyAsync(
            candidate.FullPath,
            new BytesReporter(throttle, id, OperationPhase.Verifying, payload),
            ct).ConfigureAwait(false);
        if (!verified.IsSuccess)
        {
            return null;
        }

        throttle.ReportPhaseEnd(new OperationProgress(id, OperationPhase.Verifying, payload, payload, false));

        // Only here, with the content proven equal and the payload read back, may the proof be remembered (OD24). Saves whose times
        // are the manifest's need none: status calls them up to date by itself, and an unchanged game writes nothing at all.
        if (!Diff.Compare(baseline, walk.Snapshot, DiffOptions.ManifestMetadata).IsEqual)
        {
            await _provenEqual.RememberAsync(request.Game, candidate, walk.Snapshot).ConfigureAwait(false);
        }

        return EnsureBackupResult.Reused(new BackupArchiveRef(request.Game, name, candidate.FullPath), walk.Notes, OverLimits(manifest));
    }

    private async Task<EnsureBackupResult> PublishAsync(
        GameId game,
        string archiveFolder,
        ArchiveName name,
        string stagingPath,
        List<UnreadablePath> unreadable,
        IReadOnlyList<BackupNote> notes,
        RestoreLimits? over,
        StagingAttempt attempt,
        CancellationToken ct)
    {
        for (int sequence = 0; sequence <= MaxCollisionSequence; sequence++)
        {
            ArchiveName candidate = sequence == 0 ? name : name.WithSequence(sequence);
            string target = Path.Combine(archiveFolder, candidate.FileName);
            try
            {
                // PublishNew fails on an existing name, so a verified archive never replaces another (BAK-03).
                await _files.PublishNewAsync(stagingPath, target, ct).ConfigureAwait(false);
            }
            catch (IOException) when (File.Exists(target))
            {
                continue;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return EnsureBackupResult.Failed(OperationError.Of(ErrorCode.WriteFailed, target).WithDetail(ex.Message));
            }

            attempt.StagingPath = null;
            BackupArchiveRef archive = new(game, candidate, target);
            return unreadable.Count == 0
                ? EnsureBackupResult.Created(archive, notes, over)
                : EnsureBackupResult.Partial(archive, unreadable, notes, over);
        }

        return EnsureBackupResult.Failed(OperationError.Of(ErrorCode.RenameLimitReached, archiveFolder));
    }

    // What the user is told is missing: the raw names the walk could not read, and what the pack skipped on its own.
    // A manifest path that stands in for an unspellable name is not a file and is not repeated.
    private static List<UnreadablePath> UnreadableOf(Snapshot snapshot, Manifest manifest)
    {
        HashSet<string> known = new(snapshot.Unreadable.Select(path => path.RelativePath), StringComparer.Ordinal);
        return
        [
            .. snapshot.Unreadable,
            .. manifest.Skipped.Where(path => path.RelativePath != ArchiveWriter.UnrepresentableName && known.Add(path.RelativePath)),
        ];
    }

    private static EnsureBackupResult Unreadable(string root, IReadOnlyList<UnreadablePath> unreadable)
    {
        string first = unreadable[0].RelativePath;
        string path = first == "." ? root : Path.Combine(root, first.Replace('/', Path.DirectorySeparatorChar));
        return EnsureBackupResult.Failed(OperationError.Of(ErrorCode.SaveFilesUnreadable, path), unreadable);
    }

    /// <summary>Turns the byte counts a writer or verifier reports into progress of one phase, synchronously and in order.</summary>
    private sealed class BytesReporter(ProgressThrottle throttle, OperationId id, OperationPhase phase, long total) : IProgress<long>
    {
        public void Report(long value) => throttle.Report(new OperationProgress(id, phase, value, total, false));
    }

    private async Task DeleteStagingAsync(StagingAttempt attempt, CancellationToken token)
    {
        if (attempt.StagingPath is not { } path)
        {
            return;
        }

        try
        {
            await _files.DeleteFileAsync(path, token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: a hidden *.zip.tmp is never listed as an archive, and the next run sweeps it.
        }
    }
}
