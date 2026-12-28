using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Catalog;

/// <summary>
/// One open catalog: what was last loaded, and the bytes it came from. The session is the unit the
/// writer rules name: a save goes ahead only when the file still holds the bytes this session last
/// loaded or wrote (D-01), and the first write of each on-disk version it adopts keeps a safety copy (D-03).
/// </summary>
/// <remarks>
/// The catalog path is resolved once per load (CAT-05), so a symlinked catalog is read and written at
/// its target and the link stays a link. Loads and saves on one session are serialized by an
/// instance gate; v1's process-wide static gate is not carried over.
/// </remarks>
[SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "The gate never exposes its wait handle, so it holds no unmanaged resource to release.")]
public sealed class CatalogSession
{
    // Windows error codes (low word of IOException.HResult) that mean the folder's network location
    // cannot be reached: ERROR_BAD_NETPATH, ERROR_BAD_NET_NAME, ERROR_NETWORK_UNREACHABLE.
    private static readonly HashSet<int> NetworkUnavailableCodes = [53, 67, 1231];

    private readonly CatalogService _service;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private byte[]? _baseline;

    // D-03 as amended in v2.0 (WR-03): set by a successful safety copy and cleared whenever a load adopts
    // disk bytes that differ from what the session last loaded or wrote, so the first write after a hand
    // edit keeps that edit. A reload that finds the same bytes leaves it set, so the .bak keeps holding
    // the file as it was before the session changed it.
    private bool _safetyCopyMade;

    // The bytes of the last successful load or write; what a later load compares against to tell whether
    // it adopts a hand edit.
    private byte[]? _adopted;

    internal CatalogSession(CatalogService service, string path)
    {
        _service = service;
        Path = path;
        Current = CatalogLoad.FatalLoad(path, OperationError.Of(ErrorCode.CatalogUnreadable, path));
    }

    /// <summary>The catalog path as given; messages name the file the way the user named it.</summary>
    public string Path { get; }

    /// <summary>The catalog path after link resolution, where every read and write happens (CAT-05); null when it did not resolve.</summary>
    internal string? ResolvedPath { get; private set; }

    /// <summary>What the last load or write produced.</summary>
    public CatalogLoad Current { get; private set; }

    /// <summary>
    /// Reads the catalog again, as the Refresh command does and as a refused save does (D-02). An absent
    /// file is seeded again (CAT-01); a malformed one is reported and left alone (D-07).
    /// </summary>
    /// <param name="cancellationToken">Cancels the load.</param>
    public async Task<CatalogLoad> ReloadAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await LoadCoreAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Writes <paramref name="data"/> as the catalog, or refuses and says why. The checks run in this
    /// order: a fatal load refuses (D-07); a file whose bytes differ from what this session last loaded
    /// or wrote refuses and reloads, without re-applying the change (D-01, D-02); damaged entries refuse
    /// with their lines (D-06); a game the next load would drop refuses (WR-01); a read-only file refuses
    /// (CAT-05). The byte comparison is repeated after the overlap check, right before the first write,
    /// because that check can wait seconds on a slow volume. Then the first write of an adopted on-disk version keeps the previous file as <c>&lt;name&gt;.bak</c> (D-03, D-04, WR-03), cut
    /// from the bytes that second comparison read, and the catalog is written through a temp file and a
    /// rename at the resolved path (D-05, CAT-05).
    /// </summary>
    /// <remarks>
    /// The byte comparison runs before the damaged-entry check on purpose: a user who fixed the damaged
    /// entries in the editor and then changes something in the app without Refresh gets the reload, not a
    /// stale "damaged entries" refusal.
    /// </remarks>
    /// <param name="data">The whole catalog to write; games are ordered by display name at the write.</param>
    /// <param name="edit">The act this save carries out, echoed back on a refusal; never changes what is written.</param>
    /// <param name="cancellationToken">Cancels the save before its first write; once the catalog is replaced it no longer applies.</param>
    public async Task<CatalogSaveResult> SaveAsync(CatalogData data, CatalogEdit? edit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(data);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await SaveCoreAsync(data, edit, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<CatalogSaveResult> SaveCoreAsync(CatalogData data, CatalogEdit? edit, CancellationToken cancellationToken)
    {
        // D-07: a session with no usable load has nothing it may write over.
        if (Current.Fatal is not null || _baseline is null || ResolvedPath is null)
        {
            return CatalogSaveResult.Refused(Current.Fatal ?? OperationError.Of(ErrorCode.CatalogUnreadable, Path), edit);
        }

        var resolved = ResolvedPath;
        var baseline = _baseline;

        // D-01 and D-02: refuse on any difference, then show the disk contents. Never merge, never re-apply.
        var (disk, _, readError) = await CompareWithDiskAsync(resolved, baseline, cancellationToken).ConfigureAwait(false);
        if (disk == DiskState.ReadFailed)
        {
            return CatalogSaveResult.Refused(Error(ErrorCode.CatalogWriteFailed, readError), edit);
        }

        if (disk == DiskState.Changed)
        {
            return await RefuseChangedAsync(edit, cancellationToken).ConfigureAwait(false);
        }

        // D-06: a rewrite would drop the entries that failed to load, which is a lost hand edit.
        var damaged = Current.Problems.Where(p => p.Kind != CatalogProblemKind.UnresolvableBackupRoot).ToList();
        if (damaged.Count > 0)
        {
            var lines = damaged.Where(p => p.Line is not null).Select(p => p.Line!.Value).ToList();
            var joined = string.Join(", ", lines.Select(l => l.ToString(CultureInfo.InvariantCulture)));
            return CatalogSaveResult.RefusedDamaged(
                OperationError.Of(ErrorCode.CatalogHasDamagedEntries, Path, joined),
                edit,
                lines);
        }

        // WR-01: the writer is the one place that keeps the file loadable, so it does not trust its caller.
        // A game the next load would drop would make D-06 refuse every later save until a hand repair.
        if (CatalogFile.FirstInvalidPosition(data) is { } invalid)
        {
            return CatalogSaveResult.Refused(
                OperationError.Of(ErrorCode.CatalogInvalidEntry, Path, invalid.ToString(CultureInfo.InvariantCulture)),
                edit);
        }

        // CAT-05: a read-only catalog is refused on every host, not only where the rename would fail.
        try
        {
            if ((File.GetAttributes(resolved) & FileAttributes.ReadOnly) != 0)
            {
                return CatalogSaveResult.Refused(Error(ErrorCode.CatalogWriteFailed, "The catalog file is read-only."), edit);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return CatalogSaveResult.Refused(Error(ErrorCode.CatalogWriteFailed, ex.Message), edit);
        }

        // CAT-03: an overlap on a game this save adds or changes refuses it before anything is written.
        // No safety copy and no reload: the file is unchanged, and the user picks another folder.
        var overlap = await FindOverlapAsync(data, CatalogService.CatalogDirectory(Path), cancellationToken).ConfigureAwait(false);
        if (overlap is not null)
        {
            var code = overlap.Relation == OverlapRelation.SaveFolderContainsBackup
                ? ErrorCode.LayoutSaveFolderContainsBackup
                : ErrorCode.LayoutSaveFolderInsideBackup;
            return CatalogSaveResult.Refused(OperationError.Of(code, overlap.BackupFolder), edit);
        }

        // D-01 again, now that the slow part is over: the overlap check can wait seconds on a slow volume,
        // and a hand edit saved meanwhile must not be replaced. The safety copy is cut from the bytes this
        // compare read, which are what the replace will overwrite, never from the in-memory baseline.
        var (recheck, onDisk, recheckError) = await CompareWithDiskAsync(resolved, baseline, cancellationToken).ConfigureAwait(false);
        if (recheck == DiskState.ReadFailed)
        {
            return CatalogSaveResult.Refused(Error(ErrorCode.CatalogWriteFailed, recheckError), edit);
        }

        if (recheck == DiskState.Changed)
        {
            return await RefuseChangedAsync(edit, cancellationToken).ConfigureAwait(false);
        }

        // D-03 to D-05: no write without its safety copy; once per session, through temp and rename.
        if (!_safetyCopyMade)
        {
            var safetyCopy = resolved + ".bak";
            var failure = await WriteThroughTempAsync(onDisk!, safetyCopy, File.Exists(safetyCopy), cancellationToken).ConfigureAwait(false);
            if (failure is not null)
            {
                return CatalogSaveResult.Refused(
                    OperationError.Of(ErrorCode.CatalogSafetyCopyFailed, Path, safetyCopy).WithDetail(failure),
                    edit);
            }

            _safetyCopyMade = true;
        }

        var bytes = CatalogFile.Serialize(data);
        var writeFailure = await WriteThroughTempAsync(bytes, resolved, replace: true, cancellationToken).ConfigureAwait(false);
        if (writeFailure is not null)
        {
            return CatalogSaveResult.Refused(Error(ErrorCode.CatalogWriteFailed, writeFailure), edit);
        }

        // The file is replaced, so the baseline must follow it: the token no longer applies. A cancelled
        // bookkeeping step would leave the old baseline and report the app's own write as an external edit.
        await SetLoadedAsync(resolved, bytes, CatalogService.CatalogDirectory(Path), seeded: false, adoptsDisk: false, CancellationToken.None).ConfigureAwait(false);
        return CatalogSaveResult.Saved(edit);
    }

    /// <summary>
    /// Compares the file with <paramref name="baseline"/>. A file that is gone counts as changed, so the
    /// reload seeds it again (CAT-01); a file that cannot be read is a read failure, not a change. The
    /// bytes read are returned when they equal the baseline, so a caller can write them as the safety copy.
    /// </summary>
    private static async Task<(DiskState State, byte[]? Bytes, string? Detail)> CompareWithDiskAsync(string resolved, byte[] baseline, CancellationToken cancellationToken)
    {
        try
        {
            if (!File.Exists(resolved) || new FileInfo(resolved).Length != baseline.Length)
            {
                return (DiskState.Changed, null, null);
            }

            var current = await File.ReadAllBytesAsync(resolved, cancellationToken).ConfigureAwait(false);
            return current.AsSpan().SequenceEqual(baseline)
                ? (DiskState.Unchanged, current, null)
                : (DiskState.Changed, null, null);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return (DiskState.Changed, null, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (DiskState.ReadFailed, null, ex.Message);
        }
    }

    /// <summary>D-01 and D-02: shows the disk contents by reloading and refuses; the change is never re-applied.</summary>
    private async Task<CatalogSaveResult> RefuseChangedAsync(CatalogEdit? edit, CancellationToken cancellationToken)
    {
        await LoadCoreAsync(cancellationToken).ConfigureAwait(false);
        return CatalogSaveResult.Refused(OperationError.Of(ErrorCode.CatalogChangedExternally, Path), edit);
    }

    /// <summary>
    /// Writes <paramref name="content"/> to a unique temp beside <paramref name="target"/>, then replaces the
    /// target or publishes a new one. Each step is its own <c>IFileOperations</c> call, so a crash at any of
    /// them leaves the old or the new complete file, never a torn one (D-05). Returns null on success,
    /// otherwise the failure detail for the log, after deleting the temp. When the failed replace has cost the
    /// target, the temp is the only copy left and stays.
    /// </summary>
    private async Task<string?> WriteThroughTempAsync(byte[] content, string target, bool replace, CancellationToken cancellationToken)
    {
        var files = _service.FileOperations;
        var temp = CatalogService.TempPathFor(target);
        try
        {
            await files.WriteDurableAsync(temp, content, cancellationToken).ConfigureAwait(false);
            if (replace)
            {
                await files.ReplaceFileAsync(temp, target, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                await files.PublishNewAsync(temp, target, cancellationToken).ConfigureAwait(false);
            }

            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (!replace || File.Exists(target))
            {
                await DeleteQuietlyAsync(temp).ConfigureAwait(false);
            }

            return ex.Message;
        }
        catch (OperationCanceledException)
        {
            // A cancelled save leaves the old file, and the hidden temp must not outlive it.
            await DeleteQuietlyAsync(temp).ConfigureAwait(false);
            throw;
        }
    }

    private OperationError Error(ErrorCode code, string? detail)
    {
        var error = OperationError.Of(code, Path);
        return detail is null ? error : error.WithDetail(detail);
    }

    /// <summary>
    /// Loads or seeds the catalog and replaces <see cref="Current"/> and the baseline. Caller holds the gate.
    /// A cancelled load puts the previous baseline back, so the session stays as consistent as it was and
    /// the next save is judged against what it last loaded or wrote instead of being refused for good.
    /// </summary>
    private async Task<CatalogLoad> LoadCoreAsync(CancellationToken cancellationToken)
    {
        var previousBaseline = _baseline;
        var previousResolved = ResolvedPath;
        try
        {
            return await LoadFreshAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            _baseline = previousBaseline;
            ResolvedPath = previousResolved;
            throw;
        }
    }

    private async Task<CatalogLoad> LoadFreshAsync(CancellationToken cancellationToken)
    {
        _baseline = null;
        ResolvedPath = null;

        string full;
        try
        {
            full = System.IO.Path.GetFullPath(Path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return SetFatal(ErrorCode.CatalogUnreadable, ex.Message);
        }

        var (resolved, timedOut) = await _service.Canonicalizer.ResolveAsync(full, cancellationToken).ConfigureAwait(false);
        if (timedOut)
        {
            // A folder that does not answer within the time limit is unreachable for this load (CAT-02, CAT-04).
            return SetFatal(ErrorCode.CatalogFolderUnavailable, "The catalog path did not resolve within the time limit.");
        }

        if (resolved is null)
        {
            // Fail closed: a path that cannot be resolved could point anywhere (CAT-05).
            return SetFatal(ErrorCode.CatalogUnreadable, "The catalog path could not be resolved.");
        }

        if (Directory.Exists(resolved))
        {
            return SetFatal(ErrorCode.CatalogUnreadable, "A folder is where the catalog file belongs.");
        }

        var folder = System.IO.Path.GetDirectoryName(resolved);
        var catalogDirectory = System.IO.Path.GetDirectoryName(full);

        // Two passes at most: a file that vanishes between the existence check and the read is seeded on
        // the second pass, and a seed that loses the race to another writer reads that writer's file.
        for (var pass = 0; pass < 2; pass++)
        {
            if (!File.Exists(resolved))
            {
                if (folder is null || !Directory.Exists(folder))
                {
                    // CAT-02: never create the folder and never substitute another catalog.
                    return SetFatal(ErrorCode.CatalogFolderUnavailable, "The catalog folder is missing or unreachable.");
                }

                var seed = await SeedAsync(resolved, cancellationToken).ConfigureAwait(false);
                if (seed.Outcome == SeedOutcome.Seeded)
                {
                    return await SetLoadedAsync(resolved, seed.Bytes!, catalogDirectory, seeded: true, adoptsDisk: true, cancellationToken).ConfigureAwait(false);
                }

                if (seed.Outcome == SeedOutcome.Failed)
                {
                    return SetFatal(ErrorCode.CatalogWriteFailed, seed.Detail ?? "The template could not be written.");
                }

                continue;
            }

            byte[] bytes;
            try
            {
                if (new FileInfo(resolved).Length > CatalogFile.MaxCatalogBytes)
                {
                    return SetFatal(ErrorCode.CatalogMalformed, "The file is too large to be a catalog.");
                }

                bytes = await File.ReadAllBytesAsync(resolved, cancellationToken).ConfigureAwait(false);
            }
            catch (FileNotFoundException)
            {
                continue;
            }
            catch (IOException ex) when (IsFolderUnavailable(ex))
            {
                return SetFatal(ErrorCode.CatalogFolderUnavailable, ex.Message);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return SetFatal(ErrorCode.CatalogUnreadable, ex.Message);
            }

            return await SetLoadedAsync(resolved, bytes, catalogDirectory, seeded: false, adoptsDisk: true, cancellationToken).ConfigureAwait(false);
        }

        return SetFatal(ErrorCode.CatalogUnreadable, "The catalog file kept appearing and disappearing while it was read.");
    }

    /// <summary>
    /// Writes the commented template to a temp beside the target and publishes it without overwriting,
    /// so a file another writer created meanwhile is never replaced (CAT-01).
    /// </summary>
    private async Task<(SeedOutcome Outcome, byte[]? Bytes, string? Detail)> SeedAsync(string resolved, CancellationToken cancellationToken)
    {
        var files = _service.FileOperations;
        var template = CatalogFile.SeedTemplateBytes();
        var temp = CatalogService.TempPathFor(resolved);
        try
        {
            await files.WriteDurableAsync(temp, template, cancellationToken).ConfigureAwait(false);
            await files.PublishNewAsync(temp, resolved, cancellationToken).ConfigureAwait(false);
            return (SeedOutcome.Seeded, template, null);
        }
        catch (IOException) when (File.Exists(resolved))
        {
            await DeleteQuietlyAsync(temp).ConfigureAwait(false);
            return (SeedOutcome.AlreadyExists, null, null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            await DeleteQuietlyAsync(temp).ConfigureAwait(false);
            return (SeedOutcome.Failed, null, ex.Message);
        }
    }

    /// <summary>Deletes a staging file; a failure is ignored because the original error is what the user needs.</summary>
    private async Task DeleteQuietlyAsync(string path)
    {
        try
        {
            await _service.FileOperations.DeleteFileAsync(path, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover hidden temp is harmless; the next successful write in that folder does not depend on it.
        }
    }

    // adoptsDisk: true for a load (the bytes came from disk), false for the session's own write.
    private async Task<CatalogLoad> SetLoadedAsync(string resolved, byte[] bytes, string? catalogDirectory, bool seeded, bool adoptsDisk, CancellationToken cancellationToken)
    {
        var parse = CatalogFile.Parse(bytes, _service.Paths, catalogDirectory);
        if (parse.Data is null)
        {
            // D-07: a malformed catalog keeps no baseline, so no save can ever write over it.
            return SetFatal(ErrorCode.CatalogMalformed, parse.MalformedDetail ?? "The file is not a catalog.");
        }

        // CAT-04: the verdicts are reported, never a reason to fail the load or drop a game.
        var games = LayoutGamesOf(parse.Data);
        var layout = await _service.Layout
            .CheckSomeAsync(BackupRootOf(parse.Data, catalogDirectory), [.. games.Select(g => g.Layout)], [.. games.Select(g => g.Layout)], cancellationToken)
            .ConfigureAwait(false);

        // WR-03: a hand edit adopted by a load is what the next write replaces, so it gets its own safety
        // copy. A seeded template holds nothing to keep, so it never asks for one (D-04).
        if (adoptsDisk && !seeded && _adopted is not null && !bytes.AsSpan().SequenceEqual(_adopted))
        {
            _safetyCopyMade = false;
        }

        _adopted = bytes;
        ResolvedPath = resolved;
        _baseline = bytes;
        Current = new CatalogLoad(Path, seeded, null, parse.Data, parse.Problems, layout);
        return Current;
    }

    /// <summary>
    /// The first overlap a save introduces (CAT-03): one on a game it adds or changes (a new id or a changed
    /// save folder), on any game when the backup folder changed, or on an unchanged game that was not
    /// overlapping at the last load. The last case is a new archive folder <c>&lt;root&gt;/&lt;id&gt;</c> that is a
    /// link into an unchanged game's save folder, so when anything is added or changed the whole set is
    /// checked. An overlap the user already had and did not touch does not block an unrelated save.
    /// Unknown does not refuse a save, because a save moves no save data; the action that would is
    /// refused by the pre-action check instead (CAT-04).
    /// </summary>
    private async Task<LayoutOverlap?> FindOverlapAsync(CatalogData data, string? catalogDirectory, CancellationToken cancellationToken)
    {
        var previous = Current.Data;
        var rootChanged = !string.Equals(previous.BackupRootTemplate, data.BackupRootTemplate, StringComparison.Ordinal);
        var previousFolders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in previous.Games)
        {
            previousFolders.TryAdd(game.Id, game.SaveDirTemplate);
        }

        var games = LayoutGamesOf(data);
        var touched = games
            .Where(g => rootChanged
                || !previousFolders.TryGetValue(g.Game.Id, out var folder)
                || !string.Equals(folder, g.Game.SaveDirTemplate, StringComparison.Ordinal))
            .Select(g => g.Layout.Id)
            .ToHashSet();
        if (touched.Count == 0)
        {
            return null;
        }

        var alreadyOverlapping = Current.Layout
            .Where(l => l.Verdict is LayoutOverlap)
            .Select(l => l.Id)
            .ToHashSet();
        var all = games.Select(g => g.Layout).ToList();
        var layouts = await _service.Layout
            .CheckSomeAsync(BackupRootOf(data, catalogDirectory), all, all, cancellationToken)
            .ConfigureAwait(false);
        return layouts
            .Where(l => touched.Contains(l.Id) || !alreadyOverlapping.Contains(l.Id))
            .Select(l => l.Verdict)
            .OfType<LayoutOverlap>()
            .FirstOrDefault();
    }

    /// <summary>Each game with a valid id, its save folder expanded (null when the template does not expand).</summary>
    private List<(CatalogGame Game, LayoutGame Layout)> LayoutGamesOf(CatalogData data)
    {
        var games = new List<(CatalogGame, LayoutGame)>(data.Games.Count);
        foreach (var game in data.Games)
        {
            // A game whose id is not a folder name has no archive folder to compare; the load drops it anyway.
            if (GameId.Create(game.Id) is not { } id)
            {
                continue;
            }

            var saveFolder = _service.Paths.Resolve(game.SaveDirTemplate, null);
            games.Add((game, new LayoutGame(id, saveFolder.IsSuccess ? saveFolder.Value : null)));
        }

        return games;
    }

    private string? BackupRootOf(CatalogData data, string? catalogDirectory)
    {
        var root = _service.Paths.Resolve(data.BackupRootTemplate, catalogDirectory);
        return root.IsSuccess ? root.Value : null;
    }

    private CatalogLoad SetFatal(ErrorCode code, string detail)
    {
        _baseline = null;
        Current = CatalogLoad.FatalLoad(Path, OperationError.Of(code, Path).WithDetail(detail));
        return Current;
    }

    private static bool IsFolderUnavailable(IOException exception) =>
        exception is DirectoryNotFoundException || NetworkUnavailableCodes.Contains(exception.HResult & 0xFFFF);

    private enum DiskState
    {
        Unchanged,
        Changed,
        ReadFailed,
    }

    private enum SeedOutcome
    {
        Seeded,
        AlreadyExists,
        Failed,
    }
}
