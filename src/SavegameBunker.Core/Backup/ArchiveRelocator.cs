using System.Security.Cryptography;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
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
/// compared as well. The roots are compared as absolute paths, so a link that makes one root reach into the other
/// is not resolved here; Phase 7's pre-check on resolved paths covers that.
/// </remarks>
public sealed class ArchiveRelocator
{
    private const string StagingSuffix = ".zip.tmp";
    private const int BufferSize = 81920;

    private readonly IFileOperations _files;
    private readonly TimeProvider _clock;
    private readonly ArchiveStore _store;
    private readonly ArchiveVerifier _verifier;

    internal ArchiveRelocator(IFileOperations files, TimeProvider clock, ArchiveStore store, ArchiveVerifier verifier)
    {
        _files = files;
        _clock = clock;
        _store = store;
        _verifier = verifier;
    }

    private enum Step
    {
        Copied,
        AlreadyPresent,
        TargetAppeared,
        Problem,
    }

    private readonly record struct StepResult(Step Step, OperationError? Error = null);

    /// <summary>The staging file a call owns until it is published, so the cleanup knows what to delete.</summary>
    private sealed class Attempt
    {
        public string? StagingPath { get; set; }
    }

    /// <summary>The bytes of archives handled so far against the total of every listed archive.</summary>
    private sealed class Tally(IProgress<OperationProgress>? progress, OperationId operation, long total)
    {
        private long _done;

        public void Handled(long bytes)
        {
            _done += bytes;
            progress?.Report(new OperationProgress(operation, OperationPhase.Publishing, _done, total, false));
        }

        public void ReportFinal() => progress?.Report(new OperationProgress(operation, OperationPhase.Publishing, _done, total, true));
    }

    /// <summary>
    /// Copies the archives of <paramref name="games"/> from <paramref name="fromRoot"/> to <paramref name="toRoot"/>.
    /// </summary>
    /// <param name="fromRoot">The expanded old backup root.</param>
    /// <param name="toRoot">The expanded new backup root; it must not be, lie inside or contain the old one.</param>
    /// <param name="games">The games whose archives move, in the order they are reported.</param>
    /// <param name="progress">Receives the bytes of archives handled so far against the total; the last report is final.</param>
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
        Attempt attempt = new();
        return Cancellable.RunAsync(
            token => RunAsync(fromRoot, toRoot, games, progress, operation, attempt, token),
            Result.Cancelled<RelocationReport>,
            token => DeleteStagingAsync(attempt, token),
            ct);
    }

    private async Task<Result<RelocationReport>> RunAsync(
        string fromRoot,
        string toRoot,
        IReadOnlyList<GameId> games,
        IProgress<OperationProgress>? progress,
        OperationId operation,
        Attempt attempt,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(fromRoot) || string.IsNullOrWhiteSpace(toRoot))
        {
            return Result.Fail<RelocationReport>(OperationError.Of(ErrorCode.BackupRootUnavailable, string.IsNullOrWhiteSpace(toRoot) ? toRoot : fromRoot));
        }

        try
        {
            if (WindowsPathComparer.IsSameOrInside(toRoot, fromRoot) || WindowsPathComparer.IsSameOrInside(fromRoot, toRoot))
            {
                return Result.Fail<RelocationReport>(OperationError.Of(ErrorCode.RelocationSameRoot, toRoot));
            }
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Result.Fail<RelocationReport>(OperationError.Of(ErrorCode.BackupRootUnavailable, toRoot).WithDetail(ex.Message));
        }

        // A missing or offline old root lists as "no archives", which would end as an empty success and let the caller abandon every archive on it.
        if (!_store.IsRootReachable(fromRoot))
        {
            return Result.Fail<RelocationReport>(OperationError.Of(ErrorCode.BackupRootUnavailable, fromRoot));
        }

        // Every listing is read before the first write, so the progress total is known and a root that cannot be listed is named first.
        List<(GameId Game, ArchiveListing Listing)> listed = [.. games.Select(game => (game, _store.List(fromRoot, game)))];
        Tally tally = new(progress, operation, listed.Sum(item => item.Listing.Archives.Sum(archive => archive.SizeBytes)));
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
        Attempt attempt,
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
            StepResult result = await RelocateArchiveAsync(archive, targetFolder, attempt, ct).ConfigureAwait(false);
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

    private async Task<StepResult> RelocateArchiveAsync(StoredArchive source, string targetFolder, Attempt attempt, CancellationToken ct)
    {
        string target = Path.Combine(targetFolder, source.FileName);

        // Two passes at most: a same-named archive that appears while this one is copied is compared, not replaced.
        for (int pass = 0; pass < 2; pass++)
        {
            StepResult step = File.Exists(target)
                ? await CompareAsync(source.FullPath, target, ct).ConfigureAwait(false)
                : await CopyAsync(source, target, targetFolder, attempt, ct).ConfigureAwait(false);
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

    private async Task<StepResult> CopyAsync(StoredArchive source, string target, string targetFolder, Attempt attempt, CancellationToken ct)
    {
        string staging = Path.Combine(targetFolder, "." + Guid.NewGuid().ToString("N") + StagingSuffix);
        attempt.StagingPath = staging;
        try
        {
            await _files.CopyNewAsync(source.FullPath, staging, ct).ConfigureAwait(false);

            // The copy must read back like a fresh backup, and must be the very bytes of the original.
            Result<VerifiedArchive> verified = await _verifier.VerifyAsync(staging, null, ct).ConfigureAwait(false);
            if (!verified.IsSuccess)
            {
                return await DiscardAsync(attempt, OperationError.Of(ErrorCode.VerificationFailed, target).WithDetail(verified.Error!.Detail ?? verified.Error.Code.ToString())).ConfigureAwait(false);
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
            return await DiscardAsync(attempt, OperationError.Of(ErrorCode.WriteFailed, target).WithDetail(ex.Message)).ConfigureAwait(false);
        }
    }

    private async Task<StepResult> DiscardAsync(Attempt attempt, OperationError error)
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

    private async Task DeleteStagingAsync(Attempt attempt, CancellationToken token)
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
