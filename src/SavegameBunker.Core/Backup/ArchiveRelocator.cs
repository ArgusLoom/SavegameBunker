using System.Security.Cryptography;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.Core.Backup;

/// <summary>What relocating one game's archives did.</summary>
/// <param name="Game">The game.</param>
/// <param name="Copied">How many archives were copied, verified and published at the new folder.</param>
/// <param name="AlreadyPresent">How many archives the new folder already held with identical bytes.</param>
/// <param name="Problems">What went wrong per archive or for the game's folder; the rest of the game still ran.</param>
public sealed record GameRelocation(GameId Game, int Copied, int AlreadyPresent, IReadOnlyList<OperationError> Problems);

/// <summary>What a relocation did, one entry per requested game in the order requested.</summary>
/// <param name="Games">The per-game outcomes.</param>
public sealed record RelocationReport(IReadOnlyList<GameRelocation> Games);

/// <summary>
/// Copies each game's archives from the old backup folder to a new one (BAK-15; MILESTONE-CONTEXT F4). Phase 7's
/// "change backup folder" calls it. It only ever adds files to the new folder: an original is never passed to a
/// mutating call, and an archive that already sits at the new folder is never replaced.
/// </summary>
/// <remarks>
/// The order per game is load-bearing, because it is what makes "never a published unverified archive, never an
/// overwrite" true:
/// <list type="number">
/// <item><description>List the source archives. A game with none stops here and creates nothing at the new folder.</description></item>
/// <item><description>Create the game's folder at the new root, then sweep stale <c>*.zip.tmp</c> staging files a killed run left there.</description></item>
/// <item><description>For each archive in listing order: when the name is free at the new folder, copy to a hidden staging file, verify the copy like a fresh backup, compare it byte for byte (whole-file SHA-256) with its source, and only then publish it without replacing. When the name is taken, the same comparison decides: equal bytes are already present, other bytes are a reported conflict and nothing is written.</description></item>
/// </list>
/// A copy that fails any check, an I/O error and a cancel delete the staging file; a crash leaves at most that
/// staging file, which the next run sweeps. Because an archive is compared and never overwritten, running the same
/// relocation again copies nothing. A same-named archive that appeared between the check and the publish is
/// compared as well. The roots are compared on resolved paths, so a link, a junction or a trailing separator cannot
/// make one root reach into the other; <see cref="CompareRootsAsync"/> applies the same rule before it offers a copy.
/// </remarks>
public sealed class ArchiveRelocator
{
    private const int BufferSize = 81920;
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(100);
    private const int ProgressStepsPerPhase = 16;

    private readonly IFileOperations _files;
    private readonly TimeProvider _clock;
    private readonly ArchiveStore _store;
    private readonly ArchiveVerifier _verifier;
    private readonly BoundedCanonicalizer _canonicalizer;

    internal ArchiveRelocator(IFileOperations files, TimeProvider clock, ArchiveStore store, ArchiveVerifier verifier, BoundedCanonicalizer canonicalizer)
    {
        _files = files;
        _clock = clock;
        _store = store;
        _verifier = verifier;
        _canonicalizer = canonicalizer;
    }

    private enum Step
    {
        Copied,
        AlreadyPresent,
        TargetAppeared,
        Problem,
    }

    private readonly record struct StepResult(Step Step, OperationError? Error = null);

    /// <summary>
    /// The archives and bytes handled so far against the totals of every listed archive. The bytes of the copy
    /// that is running count on top of the finished sum; when the archive ends the running part is replaced by its
    /// full listed size, so the sum stays exact whatever the copy reported and never falls. Reports from inside a
    /// copy pass through the throttle; the end of each archive and the final report always reach the caller.
    /// </summary>
    private sealed class Tally(ProgressThrottle throttle, OperationId operation, long totalBytes, int totalItems)
    {
        private long _doneBytes;
        private int _doneItems;
        private long _running;

        public void Start() => throttle.ReportPhaseEnd(Snapshot(isFinal: false));

        /// <summary>The sink for the bytes written so far by the copy of one archive of <paramref name="size"/> bytes.</summary>
        public IProgress<long> Copying(long size) => new CopyProgress(this, size);

        public void Handled(long size)
        {
            _doneBytes += size;
            _doneItems++;
            _running = 0;
            throttle.ReportPhaseEnd(Snapshot(isFinal: false));
        }

        public void ReportFinal() => throttle.Report(Snapshot(isFinal: true));

        private void Running(long copied, long size)
        {
            // A second pass over the same archive restarts the copy at zero: the figure keeps its high-water mark.
            _running = Math.Max(_running, Math.Min(copied, size));
            throttle.Report(Snapshot(isFinal: false));
        }

        private OperationProgress Snapshot(bool isFinal) =>
            new(operation, OperationPhase.Publishing, _doneBytes + _running, totalBytes, isFinal, _doneItems, totalItems);

        // Synchronous on purpose: Progress<T> would post to a thread pool and let reports arrive late and out of order.
        private sealed class CopyProgress(Tally tally, long size) : IProgress<long>
        {
            public void Report(long value) => tally.Running(value, size);
        }
    }

    /// <summary>
    /// Copies the archives of <paramref name="games"/> from <paramref name="fromRoot"/> to <paramref name="toRoot"/>.
    /// </summary>
    /// <param name="fromRoot">The expanded old backup root.</param>
    /// <param name="toRoot">The expanded new backup root; it must not be, lie inside or contain the old one.</param>
    /// <param name="games">The games whose archives move, in the order they are reported.</param>
    /// <param name="progress">
    /// Receives the archives and bytes handled so far against the totals, with the bytes of a running copy on top; the last
    /// report is final. Reports from inside one archive are throttled, the end of each archive is not.
    /// </param>
    /// <param name="operation">The id the progress reports carry.</param>
    /// <param name="ct">Cancels between two archives and inside a copy; the staging file is deleted first.</param>
    /// <returns>
    /// The report, a failed result with <see cref="ErrorCode.RelocationSameRoot"/> when the roots overlap (before
    /// any write) or <see cref="ErrorCode.BackupRootUnavailable"/> when a root is blank or unusable or the old root does not exist (an
    /// unplugged drive, an offline share), or cancelled.
    /// A problem with one archive or game is in the report and never stops the others.
    /// </returns>
    public Task<Result<RelocationReport>> RelocateAsync(
        string fromRoot,
        string toRoot,
        IReadOnlyList<GameId> games,
        IProgress<OperationProgress>? progress,
        OperationId operation,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(fromRoot);
        ArgumentNullException.ThrowIfNull(toRoot);
        ArgumentNullException.ThrowIfNull(games);
        StagingAttempt attempt = new();
        return Cancellable.RunAsync(
            token => RunAsync(fromRoot, toRoot, games, progress, operation, attempt, token),
            Result.Cancelled<RelocationReport>,
            token => DeleteStagingAsync(attempt, token),
            ct);
    }

    /// <summary>
    /// What <paramref name="toRoot"/> lacks of the archives <paramref name="fromRoot"/> holds for <paramref name="games"/>
    /// (G17): the one call that decides whether a copy is offered and what the offer says. A read-only query: it makes no
    /// call on the file operations and creates nothing, not even a missing new folder.
    /// </summary>
    /// <param name="fromRoot">The expanded old backup root.</param>
    /// <param name="toRoot">The expanded new backup root; it may not exist yet.</param>
    /// <param name="games">The games whose archives would move.</param>
    /// <param name="ct">Cancels the check.</param>
    /// <returns>
    /// The comparison; a failed result with <see cref="ErrorCode.RelocationSameRoot"/> when the roots are one folder or
    /// one lies inside the other on resolved paths (the copy refuses the same pair), <see cref="ErrorCode.LayoutUnknown"/>
    /// naming a root that did not resolve in time, or <see cref="ErrorCode.BackupRootUnavailable"/> for a blank or unusable
    /// root; or cancelled. An old root that is missing or offline is a success that says so and lists nothing.
    /// </returns>
    public Task<Result<RootComparison>> CompareRootsAsync(string fromRoot, string toRoot, IReadOnlyList<GameId> games, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(fromRoot);
        ArgumentNullException.ThrowIfNull(toRoot);
        ArgumentNullException.ThrowIfNull(games);
        return Cancellable.RunAsync(token => CompareAsync(fromRoot, toRoot, games, token), Result.Cancelled<RootComparison>, cleanup: null, ct);
    }

    private async Task<Result<RootComparison>> CompareAsync(string fromRoot, string toRoot, IReadOnlyList<GameId> games, CancellationToken ct)
    {
        if (await CheckRootsAsync(fromRoot, toRoot, ct).ConfigureAwait(false) is { } refused)
        {
            return Result.Fail<RootComparison>(refused);
        }

        BackupRootPresence presence = _store.ProbeRoot(fromRoot);
        if (presence != BackupRootPresence.Available)
        {
            return Result.Ok(new RootComparison(presence, 0, 0, 0, 0, 0, []));
        }

        int total = 0;
        long totalBytes = 0;
        int withArchives = 0;
        int missing = 0;
        long missingBytes = 0;
        List<GameId> unreadable = [];
        foreach (GameId game in games)
        {
            ct.ThrowIfCancellationRequested();
            ArchiveListing old = _store.List(fromRoot, game);
            if (!old.Readable)
            {
                unreadable.Add(game);
                continue;
            }

            if (old.Archives.Count == 0)
            {
                continue;
            }

            withArchives++;

            // A new game folder that cannot be listed shows nothing present; the copy would then name the problem per archive.
            HashSet<string> present = new(_store.List(toRoot, game).Archives.Select(archive => archive.FileName), StringComparer.OrdinalIgnoreCase);
            foreach (StoredArchive archive in old.Archives)
            {
                total++;
                totalBytes += archive.SizeBytes;
                if (!present.Contains(archive.FileName))
                {
                    missing++;
                    missingBytes += archive.SizeBytes;
                }
            }
        }

        return Result.Ok(new RootComparison(presence, total, totalBytes, withArchives, missing, missingBytes, unreadable));
    }

    /// <summary>
    /// The one rule for a pair of roots, used by the offer and by the copy so it cannot differ: a blank or unusable root,
    /// then the roots as written, then (when the old root exists, because a folder that is not there holds nothing to copy)
    /// the roots resolved, so a link or a junction cannot hide one folder behind two spellings. Null means the pair is fine.
    /// </summary>
    private async Task<OperationError?> CheckRootsAsync(string fromRoot, string toRoot, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(fromRoot) || string.IsNullOrWhiteSpace(toRoot))
        {
            return OperationError.Of(ErrorCode.BackupRootUnavailable, string.IsNullOrWhiteSpace(toRoot) ? toRoot : fromRoot);
        }

        try
        {
            if (WindowsPathComparer.IsSameOrInside(toRoot, fromRoot) || WindowsPathComparer.IsSameOrInside(fromRoot, toRoot))
            {
                return OperationError.Of(ErrorCode.RelocationSameRoot, toRoot);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return OperationError.Of(ErrorCode.BackupRootUnavailable, toRoot).WithDetail(ex.Message);
        }

        if (_store.ProbeRoot(fromRoot) != BackupRootPresence.Available)
        {
            return null;
        }

        // Each root resolves once; a path that does not resolve in time or at all is Unknown and fails closed.
        string? from = await _canonicalizer.CanonicalizeAsync(fromRoot, ct).ConfigureAwait(false);
        if (from is null)
        {
            return OperationError.Of(ErrorCode.LayoutUnknown, fromRoot);
        }

        string? to = await _canonicalizer.CanonicalizeAsync(toRoot, ct).ConfigureAwait(false);
        if (to is null)
        {
            return OperationError.Of(ErrorCode.LayoutUnknown, toRoot);
        }

        return WindowsPathComparer.IsSameOrInside(to, from) || WindowsPathComparer.IsSameOrInside(from, to)
            ? OperationError.Of(ErrorCode.RelocationSameRoot, toRoot)
            : null;
    }

    private async Task<Result<RelocationReport>> RunAsync(
        string fromRoot,
        string toRoot,
        IReadOnlyList<GameId> games,
        IProgress<OperationProgress>? progress,
        OperationId operation,
        StagingAttempt attempt,
        CancellationToken ct)
    {
        if (await CheckRootsAsync(fromRoot, toRoot, ct).ConfigureAwait(false) is { } refused)
        {
            return Result.Fail<RelocationReport>(refused);
        }

        // A missing or offline old root lists as "no archives", which would end as an empty success and let the caller abandon every archive on it.
        if (!_store.IsRootReachable(fromRoot))
        {
            return Result.Fail<RelocationReport>(OperationError.Of(ErrorCode.BackupRootUnavailable, fromRoot));
        }

        // Every listing is read before the first write, so the progress total is known and a root that cannot be listed is named first.
        List<(GameId Game, ArchiveListing Listing)> listed = [.. games.Select(game => (game, _store.List(fromRoot, game)))];
        Tally tally = new(
            new ProgressThrottle(progress, _clock, ProgressInterval, ProgressStepsPerPhase),
            operation,
            listed.Sum(item => item.Listing.Archives.Sum(archive => archive.SizeBytes)),
            listed.Sum(item => item.Listing.Archives.Count));
        tally.Start();
        List<GameRelocation> report = [];
        foreach ((GameId game, ArchiveListing listing) in listed)
        {
            report.Add(await RelocateGameAsync(fromRoot, toRoot, game, listing, attempt, tally, ct).ConfigureAwait(false));
        }

        tally.ReportFinal();
        return Result.Ok(new RelocationReport(report));
    }

    private async Task<GameRelocation> RelocateGameAsync(
        string fromRoot,
        string toRoot,
        GameId game,
        ArchiveListing listing,
        StagingAttempt attempt,
        Tally tally,
        CancellationToken ct)
    {
        List<OperationError> problems = [];
        if (!listing.Readable)
        {
            problems.Add(OperationError.Of(ErrorCode.ArchiveUnreadable, Path.Combine(fromRoot, game.Value)));
            return new GameRelocation(game, 0, 0, problems);
        }

        if (listing.Archives.Count == 0)
        {
            return new GameRelocation(game, 0, 0, problems);
        }

        string targetFolder = Path.Combine(toRoot, game.Value);
        try
        {
            await _files.CreateDirectoryAsync(targetFolder, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            problems.Add(OperationError.Of(ErrorCode.WriteFailed, targetFolder).WithDetail(ex.Message));
            return new GameRelocation(game, 0, 0, problems);
        }

        await _store.SweepStagingAsync(targetFolder, ct).ConfigureAwait(false);

        int copied = 0;
        int present = 0;
        foreach (StoredArchive archive in listing.Archives)
        {
            ct.ThrowIfCancellationRequested();
            StepResult result = await RelocateArchiveAsync(archive, targetFolder, attempt, tally.Copying(archive.SizeBytes), ct).ConfigureAwait(false);
            switch (result.Step)
            {
                case Step.Copied:
                    copied++;
                    break;
                case Step.AlreadyPresent:
                    present++;
                    break;
                default:
                    problems.Add(result.Error!);
                    break;
            }

            tally.Handled(archive.SizeBytes);
        }

        return new GameRelocation(game, copied, present, problems);
    }

    private async Task<StepResult> RelocateArchiveAsync(StoredArchive source, string targetFolder, StagingAttempt attempt, IProgress<long> copied, CancellationToken ct)
    {
        string target = Path.Combine(targetFolder, source.FileName);

        // Two passes at most: a same-named archive that appears while this one is copied is compared, not replaced.
        for (int pass = 0; pass < 2; pass++)
        {
            StepResult step = File.Exists(target)
                ? await CompareAsync(source.FullPath, target, ct).ConfigureAwait(false)
                : await CopyAsync(source, target, targetFolder, attempt, copied, ct).ConfigureAwait(false);
            if (step.Step != Step.TargetAppeared)
            {
                return step;
            }
        }

        return new StepResult(Step.Problem, OperationError.Of(ErrorCode.WriteFailed, target));
    }

    private async Task<StepResult> CompareAsync(string source, string target, CancellationToken ct)
    {
        Result<string> original = await HashAsync(source, ct).ConfigureAwait(false);
        if (!original.IsSuccess)
        {
            return new StepResult(Step.Problem, original.Error);
        }

        Result<string> existing = await HashAsync(target, ct).ConfigureAwait(false);
        if (!existing.IsSuccess)
        {
            return new StepResult(Step.Problem, existing.Error);
        }

        return string.Equals(original.Value, existing.Value, StringComparison.Ordinal)
            ? new StepResult(Step.AlreadyPresent)
            : new StepResult(Step.Problem, OperationError.Of(ErrorCode.RelocationConflict, target));
    }

    private async Task<StepResult> CopyAsync(StoredArchive source, string target, string targetFolder, StagingAttempt attempt, IProgress<long> copied, CancellationToken ct)
    {
        string staging = ArchiveStore.NewStagingPath(targetFolder);
        attempt.StagingPath = staging;
        try
        {
            await _files.CopyNewAsync(source.FullPath, staging, copied, ct).ConfigureAwait(false);

            // The copy must read back like a fresh backup, and must be the very bytes of the original.
            Result<VerifiedArchive> verified = await _verifier.VerifyAsync(staging, null, ct).ConfigureAwait(false);
            if (!verified.IsSuccess)
            {
                return await DiscardAsync(attempt, OperationError.Of(ErrorCode.VerificationFailed, target).WithCause(verified.Error!.Code).WithDetail(verified.Error.Detail ?? verified.Error.Code.ToString())).ConfigureAwait(false);
            }

            Result<string> original = await HashAsync(source.FullPath, ct).ConfigureAwait(false);
            Result<string> copy = await HashAsync(staging, ct).ConfigureAwait(false);
            if (!original.IsSuccess || !copy.IsSuccess)
            {
                return await DiscardAsync(attempt, (original.Error ?? copy.Error)!).ConfigureAwait(false);
            }

            if (!string.Equals(original.Value, copy.Value, StringComparison.Ordinal))
            {
                return await DiscardAsync(attempt, OperationError.Of(ErrorCode.VerificationFailed, target).WithDetail("The copy differs from the original.")).ConfigureAwait(false);
            }

            try
            {
                // PublishNew fails on an existing name, so an archive is never replaced.
                await _files.PublishNewAsync(staging, target, ct).ConfigureAwait(false);
            }
            catch (IOException) when (File.Exists(target))
            {
                await DeleteStagingAsync(attempt, CancellationToken.None).ConfigureAwait(false);
                return new StepResult(Step.TargetAppeared);
            }

            attempt.StagingPath = null;
            return new StepResult(Step.Copied);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The copy reads and writes in one call, so ask the original which side failed: one that cannot be read is named itself.
            Result<string> original = await HashAsync(source.FullPath, ct).ConfigureAwait(false);
            return await DiscardAsync(attempt, original.Error ?? OperationError.Of(ErrorCode.WriteFailed, target).WithDetail(ex.Message)).ConfigureAwait(false);
        }
    }

    private async Task<StepResult> DiscardAsync(StagingAttempt attempt, OperationError error)
    {
        await DeleteStagingAsync(attempt, CancellationToken.None).ConfigureAwait(false);
        return new StepResult(Step.Problem, error);
    }

    // Whole-file SHA-256 of an archive, opened through the bounded retry on a sharing violation.
    private async Task<Result<string>> HashAsync(string path, CancellationToken ct)
    {
        Result<Stream> opened = await ArchiveOpener.OpenAsync(_files, _clock, path, ct).ConfigureAwait(false);
        if (!opened.IsSuccess)
        {
            return Result.Fail<string>(opened.Error!);
        }

        try
        {
            Stream stream = opened.Value!;
            await using (stream.ConfigureAwait(false))
            {
                using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                byte[] buffer = new byte[BufferSize];
                int read;
                while ((read = await stream.ReadAsync(buffer.AsMemory(), ct).ConfigureAwait(false)) > 0)
                {
                    hash.AppendData(buffer, 0, read);
                }

                return Result.Ok(Convert.ToHexStringLower(hash.GetHashAndReset()));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Result.Fail<string>(ArchiveOpener.ToError(path, ex));
        }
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
            attempt.StagingPath = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort: a hidden *.zip.tmp is never listed as an archive, and the next run sweeps it.
            attempt.StagingPath = null;
        }
    }
}
