using System.Collections.Concurrent;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Scan;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>
/// An <see cref="IShellEngine"/> for view-model tests: a real <see cref="OperationQueue"/>, so the queue's
/// state, ordering and fault handling are the real ones, and scripted results for everything behind it. A backup
/// can be held open with <see cref="Hold"/> so a test looks at the shell while an operation runs, with no sleeps.
/// </summary>
internal sealed class FakeEngine : IShellEngine
{
    private readonly TimeProvider _clock;
    private CatalogData _data;
    private readonly ConcurrentDictionary<GameId, int> _checkCalls = new();
    private readonly ConcurrentDictionary<GameId, bool> _backedUp = new();
    private readonly ConcurrentDictionary<GameId, Gate> _checkHolds = new();
    private readonly ConcurrentDictionary<GameId, Gate> _backUpHolds = new();
    private readonly ConcurrentQueue<string> _backUpOrder = new();
    private readonly ConcurrentDictionary<GameId, Gate> _extractHolds = new();
    private readonly ConcurrentDictionary<GameId, Gate> _swapHolds = new();
    private readonly ConcurrentQueue<string> _restoreLog = new();
    private readonly ConcurrentQueue<(string Game, DateTime TakenAt)> _restoreChecks = new();
    private Gate? _hold;
    private Gate? _listHold;
    private Gate? _loadHold;
    private Gate? _leftoverHold;
    private Gate? _compareHold;
    private int _backUpCalls;
    private int _probeCalls;

    /// <summary>Creates the fake with one catalog game per entry of <paramref name="games"/> (id, display name).</summary>
    public FakeEngine(params (string Id, string Name)[] games)
    {
        _clock = TimeProvider.System;
        Queue = new OperationQueue(_clock);
        _data = new CatalogData("C:/fake/backups", [.. games.Select(game => new CatalogGame(game.Id, game.Name, "C:/fake/saves/" + game.Id))]);
    }

    /// <inheritdoc />
    public OperationQueue Queue { get; }

    /// <summary>Changes the games list on disk: the next load reads it.</summary>
    public void SetGames(params (string Id, string Name)[] games) =>
        _data = new CatalogData("C:/fake/backups", [.. games.Select(game => new CatalogGame(game.Id, game.Name, "C:/fake/saves/" + game.Id))]);

    /// <summary>The catalog <see cref="LoadCatalogAsync"/> returns.</summary>
    public CatalogLoad Catalog => new("C:/fake/games.json", Seeded, Fatal, Fatal is null ? _data : new CatalogData(null, []), Problems, Layout);

    /// <summary>Set when the games list was written fresh by this load: the first-run window.</summary>
    public bool Seeded { get; set; }

    /// <summary>Why the games list cannot be used at all, or null.</summary>
    public OperationError? Fatal { get; set; }

    /// <summary>The entries of the games list that were left out, as the load reports them.</summary>
    public IReadOnlyList<CatalogProblem> Problems { get; set; } = [];

    /// <summary>When set, a load throws it instead of returning the catalog.</summary>
    public Exception? LoadThrows { get; set; }

    /// <summary>What the engine did, in order, as short words ("load", "check" ...): a test of the start reads the order from it. Safe to add to from any thread.</summary>
    public ConcurrentQueue<string> Events { get; } = new();

    /// <summary>Holds the next load of the games list open after it has started, until <see cref="Gate.Release"/> is called.</summary>
    public Gate HoldLoad() => _loadHold = new Gate();

    /// <summary>The layout verdicts the catalog load carries; none by default, which reads as disjoint.</summary>
    public IReadOnlyList<GameLayout> Layout { get; set; } = [];

    /// <summary>What a backup returns; by default a new archive named for the game.</summary>
    public Func<EnsureBackupRequest, EnsureBackupResult>? BackUpResult { get; set; }

    /// <summary>When set, a backup throws it instead of returning a result.</summary>
    public Exception? BackUpThrows { get; set; }

    /// <summary>What a status check returns; by default Never backed up, or Up to date once the fake backed the game up.</summary>
    public Func<GameId, StatusReport>? StatusResult { get; set; }

    /// <summary>What the backup root probe answers; Available unless a test says otherwise.</summary>
    public BackupRootPresence Presence { get; set; } = BackupRootPresence.Available;

    /// <summary>What an archive listing returns; by default no archives.</summary>
    public Func<GameId, ArchiveListing>? Listing { get; set; }

    /// <summary>How many times the root was probed.</summary>
    public int ProbeCalls => Volatile.Read(ref _probeCalls);

    /// <summary>How many status checks of <paramref name="game"/> finished.</summary>
    public int CheckCalls(string game) => _checkCalls.GetValueOrDefault(GameId.Create(game)!);

    /// <summary>Holds the next status check of <paramref name="game"/> open after it has started, until <see cref="Gate.Release"/> is called.</summary>
    public Gate HoldCheck(string game) => _checkHolds[GameId.Create(game)!] = new Gate();

    /// <summary>Holds the next backup of <paramref name="game"/> open after it has started, until <see cref="Gate.Release"/> is called or the operation is cancelled.</summary>
    public Gate HoldBackUp(string game) => _backUpHolds[GameId.Create(game)!] = new Gate();

    /// <summary>The games a backup was started for, in the order the engine saw them.</summary>
    public IReadOnlyList<string> BackUpOrder => [.. _backUpOrder];

    /// <summary>Holds the next archive listing open after it has started, until <see cref="Gate.Release"/> is called.</summary>
    public Gate HoldListing() => _listHold = new Gate();

    /// <summary>Runs inside a backup, before it is held, with the progress sink the caller gave; a test reports through it.</summary>
    public Action<EnsureBackupRequest, IProgress<OperationProgress>?>? DuringBackUp { get; set; }

    /// <summary>How many times a backup was run.</summary>
    public int BackUpCalls => Volatile.Read(ref _backUpCalls);

    /// <summary>Holds the next backup open after it has started, until <see cref="Gate.Release"/> is called.</summary>
    public Gate Hold() => _hold = new Gate();

    /// <summary>A new archive of <paramref name="game"/> taken now, as the real engine would report it.</summary>
    public EnsureBackupResult Created(GameId game) =>
        EnsureBackupResult.Created(new BackupArchiveRef(
            game,
            ArchiveName.ForBackup(_clock.GetLocalNow(), ArchiveKind.Complete),
            "C:/fake/backups/" + game.Value + "/archive.zip"));

    /// <summary>Every path <see cref="LoadCatalogAsync"/> was asked to open, in order: a test proves a list was, or was never, read.</summary>
    public ConcurrentQueue<string> LoadPaths { get; } = new();

    /// <summary>When it returns a load for a path, <see cref="LoadCatalogAsync"/> gives that load instead of <see cref="Catalog"/>.</summary>
    public Func<string, CatalogLoad?>? LoadOverride { get; set; }

    /// <summary>The paths written as the open games list through <see cref="RecordOpenCatalogAsync"/>, in order.</summary>
    public ConcurrentQueue<string> Recorded { get; } = new();

    /// <inheritdoc />
    public Task RecordOpenCatalogAsync(string path, CancellationToken cancellationToken)
    {
        Recorded.Enqueue(path);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task<CatalogLoad> LoadCatalogAsync(string path, CancellationToken cancellationToken)
    {
        LoadPaths.Enqueue(path);
        Events.Enqueue("load");
        if (_loadHold is { } hold)
        {
            _loadHold = null;
            hold.Entered.TrySetResult();
            await hold.Released.Task.WaitAsync(cancellationToken);
        }

        return LoadThrows is { } failure ? throw failure : LoadOverride?.Invoke(path) ?? Catalog;
    }

    /// <inheritdoc />
    public async Task<EnsureBackupResult> BackUpAsync(EnsureBackupRequest request, IProgress<OperationProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Interlocked.Increment(ref _backUpCalls);
        _backUpOrder.Enqueue(request.Game.Value);
        DuringBackUp?.Invoke(request, progress);
        if (_backUpHolds.TryRemove(request.Game, out Gate? gameHold))
        {
            gameHold.Entered.TrySetResult();
            await gameHold.Released.Task.WaitAsync(cancellationToken);
        }

        if (_hold is { } hold)
        {
            hold.Entered.TrySetResult();
            await hold.Released.Task.WaitAsync(cancellationToken);
        }

        if (BackUpThrows is { } failure)
        {
            throw failure;
        }

        if (BackUpResult is null)
        {
            _backedUp[request.Game] = true;
        }

        return BackUpResult?.Invoke(request) ?? Created(request.Game);
    }

    /// <summary>What a restore returns once it was confirmed and went through; by default Restored with no safety copy and no leftover.</summary>
    public Func<RestoreRequest, RestoreOutcome>? RestoreResult { get; set; }

    /// <summary>The question the engine asks before it writes; by default the saves are older than the archive and the folder is a plain one.</summary>
    public Func<RestoreRequest, RestorePrompt>? PromptFor { get; set; }

    /// <summary>The restores the engine ran, in order, as "game:archive file name".</summary>
    public IReadOnlyList<string> RestoreLog => [.. _restoreLog];

    /// <summary>The checks made right after a restore, in order: the game and the time of the archive that was restored.</summary>
    public IReadOnlyList<(string Game, DateTime TakenAt)> RestoreChecks => [.. _restoreChecks];

    /// <summary>Holds the next restore of <paramref name="game"/> after its question was answered yes and before the swap begins; a cancel ends it as Cancelled.</summary>
    public Gate HoldExtract(string game) => _extractHolds[GameId.Create(game)!] = new Gate();

    /// <summary>Holds the next restore of <paramref name="game"/> inside the final step: the swap has begun, so a cancel cannot reach it.</summary>
    public Gate HoldSwap(string game) => _swapHolds[GameId.Create(game)!] = new Gate();

    /// <inheritdoc />
    public async Task<RestoreOutcome> RestoreAsync(
        RestoreRequest request,
        Func<RestorePrompt, CancellationToken, ValueTask<bool>> confirm,
        Action? onSwapBegin,
        IProgress<OperationProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(confirm);
        _restoreLog.Enqueue(request.Game.Value + ":" + request.Archive.FileName);
        RestorePrompt prompt = PromptFor?.Invoke(request)
            ?? new RestorePrompt(request.Game, request.Archive, "C:/fake/saves/" + request.Game.Value, "C:/fake/saves/" + request.Game.Value, request.Archive.Instant.UtcDateTime.AddHours(-1), true);
        bool confirmed;
        try
        {
            confirmed = await confirm(prompt, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return RestoreOutcome.Cancelled();
        }

        if (!confirmed)
        {
            return RestoreOutcome.Declined();
        }

        try
        {
            if (_extractHolds.TryRemove(request.Game, out Gate? extract))
            {
                extract.Entered.TrySetResult();
                await extract.Released.Task.WaitAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException)
        {
            return RestoreOutcome.Cancelled();
        }

        onSwapBegin?.Invoke();
        if (_swapHolds.TryRemove(request.Game, out Gate? swap))
        {
            swap.Entered.TrySetResult();
            await swap.Released.Task;
        }

        return RestoreResult?.Invoke(request) ?? RestoreOutcome.Restored(null, null, []);
    }

    /// <inheritdoc />
    public Task<StatusReport> CheckStatusAfterRestoreAsync(CatalogLoad catalog, GameId game, DateTime restoredArchiveTakenAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        _restoreChecks.Enqueue((game.Value, restoredArchiveTakenAt));
        _checkCalls.AddOrUpdate(game, 1, (_, count) => count + 1);
        return Task.FromResult(Reports.Of(StatusVerdictKind.UpToDate, newest: restoredArchiveTakenAt, game: game.Value));
    }

    /// <inheritdoc />
    public ArchiveListing ListArchives(string? backupRoot, GameId game)
    {
        if (_listHold is { } hold)
        {
            _listHold = null;
            hold.Entered.TrySetResult();
            hold.Released.Task.Wait(TimeSpan.FromSeconds(30));
        }

        return Listing?.Invoke(game) ?? new ArchiveListing(true, []);
    }

    /// <summary>What a delete of a backup answers; by default it succeeds with the path it was given.</summary>
    public Func<GameId, string, Result<string>>? DeleteResult { get; set; }

    /// <summary>Every delete that was asked for, in order: the game and the path. The fake deletes nothing.</summary>
    public ConcurrentQueue<(string Game, string Path)> Deleted { get; } = new();

    /// <inheritdoc />
    public Task<Result<string>> DeleteArchiveAsync(CatalogLoad catalog, GameId game, string archivePath, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        cancellationToken.ThrowIfCancellationRequested();
        Deleted.Enqueue((game.Value, archivePath));
        Events.Enqueue("delete");
        return Task.FromResult(DeleteResult?.Invoke(game, archivePath) ?? Result.Ok(archivePath));
    }

    /// <inheritdoc />
    public BackupRootPresence ProbeRoot(string? backupRoot)
    {
        Interlocked.Increment(ref _probeCalls);
        return Presence;
    }

    /// <summary>The free space the probe reports; null by default.</summary>
    public long? Free { get; set; }

    /// <inheritdoc />
    public long? FreeSpaceOf(string? backupRoot) => Free;

    /// <inheritdoc />
    public async Task<StatusReport> CheckStatusAsync(CatalogLoad catalog, GameId game, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (_checkHolds.TryRemove(game, out Gate? hold))
        {
            hold.Entered.TrySetResult();
            await hold.Released.Task.WaitAsync(cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        _checkCalls.AddOrUpdate(game, 1, (_, count) => count + 1);
        Events.Enqueue("check");
        return StatusResult?.Invoke(game)
            ?? (_backedUp.ContainsKey(game)
                ? Reports.Of(StatusVerdictKind.UpToDate, newest: _clock.GetLocalNow().DateTime, game: game.Value)
                : Reports.Of(StatusVerdictKind.NeverBackedUp, game: game.Value));
    }

    /// <summary>What the probe of the known games answers; by default nothing is on this PC.</summary>
    public IReadOnlyList<KnownGamePlace> KnownPlaces { get; set; } = [];

    /// <summary>When set, the probe of the known games answers only once it completes.</summary>
    public TaskCompletionSource? KnownPlacesHeld { get; set; }

    /// <summary>The managed thread of every probe of the known games, in order.</summary>
    public ConcurrentQueue<int> KnownProbeThreads { get; } = new();

    /// <inheritdoc />
    public async Task<IReadOnlyList<KnownGamePlace>> ProbeKnownGamesAsync(CancellationToken cancellationToken)
    {
        KnownProbeThreads.Enqueue(Environment.CurrentManagedThreadId);
        if (KnownPlacesHeld is { } held)
        {
            await held.Task.WaitAsync(cancellationToken);
        }

        return KnownPlaces;
    }

    /// <summary>
    /// What the scan of the known games finds, with the catalog it was given and the sink it reports to; by default nothing. It runs before
    /// <see cref="GamesScanHold"/> holds the scan open.
    /// </summary>
    public Func<CatalogLoad, IProgress<ScanProgress>?, ScanResult>? GamesScan { get; set; }

    /// <summary>When set, the next scan of the known games waits here until it is released or cancelled.</summary>
    public Gate? GamesScanHold { get; set; }

    /// <summary>The token of the last scan of the known games.</summary>
    public CancellationToken GamesScanToken { get; private set; }

    /// <inheritdoc />
    public async Task<ScanResult> ScanKnownGamesAsync(CatalogLoad catalog, IProgress<ScanProgress>? progress, CancellationToken cancellationToken)
    {
        GamesScanToken = cancellationToken;
        Events.Enqueue("scan-games");
        ScanResult result = GamesScan?.Invoke(catalog, progress) ?? new ScanResult([], [], 0);
        if (GamesScanHold is { } hold)
        {
            GamesScanHold = null;
            hold.Entered.TrySetResult();
            await hold.Released.Task.WaitAsync(cancellationToken);
        }

        return result;
    }

    /// <inheritdoc />
    public string? ResolveSaveFolder(string template) => template;

    /// <inheritdoc />
    public Result<string> ResolveBackupRoot(CatalogLoad load) => BackupRootError is { } error
        ? Result.Fail<string>(error)
        : Result.Ok(load.Data.BackupRootTemplate ?? "C:/fake/backups");

    /// <summary>When set, the backup folder cannot be worked out, as for a games list that names none.</summary>
    public OperationError? BackupRootError { get; set; }

    /// <summary>The backup folder the games list names; null is a list with no folder chosen yet.</summary>
    public string? BackupRootTemplate
    {
        get => _data.BackupRootTemplate;
        set => _data = _data with { BackupRootTemplate = value };
    }

    /// <summary>What a comparison of two backup folders answers; by default the old folder is there and nothing is missing at the new one.</summary>
    public Func<string, string, IReadOnlyList<GameId>, Result<RootComparison>>? Compare { get; set; }

    /// <summary>The comparisons made, in order, as "from|to".</summary>
    public ConcurrentQueue<string> Comparisons { get; } = new();

    /// <summary>Holds the next comparison open after it has started, until <see cref="Gate.Release"/> is called.</summary>
    public Gate HoldCompare() => _compareHold = new Gate();

    /// <inheritdoc />
    public async Task<Result<RootComparison>> CompareRootsAsync(string fromRoot, string toRoot, IReadOnlyList<GameId> games, CancellationToken cancellationToken)
    {
        Comparisons.Enqueue(fromRoot + "|" + toRoot);
        Events.Enqueue("compare");
        if (_compareHold is { } hold)
        {
            _compareHold = null;
            hold.Entered.TrySetResult();
            await hold.Released.Task.WaitAsync(cancellationToken);
        }

        return Compare?.Invoke(fromRoot, toRoot, games) ?? Result.Ok(new RootComparison(BackupRootPresence.Available, 0, 0, 0, 0, 0, []));
    }

    /// <summary>
    /// What a copy answers while it runs: the games it was asked for, the progress sink and the operation id. By default every game ends with
    /// nothing copied and no problem.
    /// </summary>
    public Func<IReadOnlyList<GameId>, IProgress<OperationProgress>?, OperationId, CancellationToken, Task<Result<RelocationReport>>>? Relocate { get; set; }

    /// <summary>The copies started, in order, as "from|to".</summary>
    public ConcurrentQueue<string> Relocations { get; } = new();

    /// <inheritdoc />
    public async Task<Result<RelocationReport>> RelocateAsync(
        string fromRoot,
        string toRoot,
        IReadOnlyList<GameId> games,
        IProgress<OperationProgress>? progress,
        OperationId operation,
        CancellationToken cancellationToken)
    {
        Relocations.Enqueue(fromRoot + "|" + toRoot);
        Events.Enqueue("relocate");
        if (Relocate is { } scripted)
        {
            return await scripted(games, progress, operation, cancellationToken);
        }

        return Result.Ok(new RelocationReport([.. games.Select(game => new GameRelocation(game, 0, 0, []))]));
    }

    /// <inheritdoc />
    public CatalogLoad CurrentCatalog => Catalog;

    /// <summary>What a save of the catalog does; by default it takes the data and answers Saved.</summary>
    public Func<CatalogData, CatalogEdit, CatalogSaveResult>? SaveResult { get; set; }

    /// <summary>Runs at the start of every save, so a test can look at the window (is a dialog still open?) at the moment the list is written.</summary>
    public Action? BeforeSave { get; set; }

    /// <summary>The edits the shell asked to save, in order.</summary>
    public List<CatalogEdit> Saves { get; } = [];

    /// <inheritdoc />
    public Task<CatalogSaveResult> SaveCatalogAsync(CatalogData data, CatalogEdit edit, CancellationToken cancellationToken)
    {
        Saves.Add(edit);
        Events.Enqueue("save");
        BeforeSave?.Invoke();
        if (SaveResult is { } scripted)
        {
            return Task.FromResult(scripted(data, edit));
        }

        _data = data;
        return Task.FromResult(CatalogSaveResult.Saved(edit));
    }

    /// <summary>What a folder probe answers; by default the text is usable and overlaps nothing.</summary>
    public Func<string, FolderProbe>? Probe { get; set; }

    /// <inheritdoc />
    public Task<FolderProbe> ProbeFolderAsync(CatalogLoad catalog, string folderText, CancellationToken cancellationToken) =>
        Task.FromResult(Probe?.Invoke(folderText) ?? new FolderProbe(folderText, null));

    /// <summary>What a save folder probe answers: the game and the typed text; by default the folder is found with four files of 3.3 MB and overlaps nothing.</summary>
    public Func<GameId, string, CancellationToken, Task<SaveFolderProbe>>? SaveProbe { get; set; }

    /// <summary>The save folder probes made, in order, as "game:text".</summary>
    public ConcurrentQueue<string> SaveProbes { get; } = new();

    /// <inheritdoc />
    public Task<SaveFolderProbe> ProbeSaveFolderAsync(CatalogLoad catalog, GameId game, string folderText, CancellationToken cancellationToken)
    {
        SaveProbes.Enqueue(game.Value + ":" + folderText);
        return SaveProbe?.Invoke(game, folderText, cancellationToken)
            ?? Task.FromResult(new SaveFolderProbe(folderText, SaveFolderKind.Found, 4, 3_400_000, null, null, false));
    }

    /// <inheritdoc />
    public async Task<bool> OverlapsBackupFolderAsync(CatalogLoad catalog, GameId game, string saveFolder, CancellationToken cancellationToken) =>
        SaveProbe is { } probe && (await probe(game, saveFolder, cancellationToken)).Overlap is not null;

    /// <inheritdoc />
    public string ToSaveTemplate(string absolutePath) => absolutePath.Replace('\\', '/');

    /// <inheritdoc />
    public string JournalsFolder { get; set; } = "C:/fake/localdata/journals";

    /// <summary>What the scan finds; by default a readable folder with no journal.</summary>
    public RecoveryScan Scan { get; set; } = new(true, []);

    /// <summary>When set, the scan throws it.</summary>
    public Exception? ScanThrows { get; set; }

    /// <summary>Runs inside a scan before it answers, with the number of the scan (1 is the first): a test changes what is found, or cancels.</summary>
    public Action<int>? DuringScan { get; set; }

    private int _scans;

    /// <summary>The assessment of a journal: the journal and how many times it was assessed before (0 the first time).</summary>
    public Func<JournalEntry, int, RecoveryAssessment>? Assess { get; set; }

    /// <summary>The outcome of an action: the assessment that was shown, the choice (null for the silent action) and how many times that journal was run before.</summary>
    public Func<RecoveryAssessment, RecoveryChoice?, int, RecoveryOutcome>? Execute { get; set; }

    /// <summary>What the scan for left-behind folders finds.</summary>
    public List<GameLeftover> Leftovers { get; } = [];

    /// <summary>Each action that ran: the journal file name, then the choice or "silent"; the assessment of the journal that ran is kept beside it.</summary>
    public ConcurrentQueue<(string Journal, RecoveryChoice? Choice, RecoveryAssessment Shown)> Executed { get; } = new();

    private readonly ConcurrentDictionary<string, int> _assessed = new();
    private readonly ConcurrentDictionary<string, int> _executed = new();

    /// <inheritdoc />
    public Task<RecoveryScan> ScanRecoveryAsync(CancellationToken cancellationToken)
    {
        Events.Enqueue("scan");
        DuringScan?.Invoke(Interlocked.Increment(ref _scans));
        return ScanThrows is { } failure ? Task.FromException<RecoveryScan>(failure) : Task.FromResult(Scan);
    }

    /// <inheritdoc />
    public Task<RecoveryAssessment> AssessRecoveryAsync(JournalEntry entry, IProgress<long>? bytes, CancellationToken cancellationToken)
    {
        Events.Enqueue("assess");
        int before = _assessed.AddOrUpdate(entry.Path, 1, (_, count) => count + 1) - 1;
        return Task.FromResult((Assess ?? throw new InvalidOperationException("No assessment was scripted."))(entry, before));
    }

    /// <inheritdoc />
    public Task<RecoveryOutcome> ExecuteRecoveryAsync(RecoveryAssessment shown, RecoveryChoice? choice, IProgress<long>? bytes, CancellationToken cancellationToken)
    {
        Events.Enqueue("execute");
        int before = _executed.AddOrUpdate(shown.Entry.Path, 1, (_, count) => count + 1) - 1;
        Executed.Enqueue((shown.Entry.Path, choice, shown));
        return Task.FromResult((Execute ?? throw new InvalidOperationException("No action was scripted."))(shown, choice, before));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<GameLeftover>> FindLeftoversAsync(CatalogLoad catalog, CancellationToken cancellationToken)
    {
        Events.Enqueue("leftovers");
        if (_leftoverHold is { } hold)
        {
            hold.Entered.TrySetResult();
            await hold.Released.Task.WaitAsync(cancellationToken);
        }

        return [.. Leftovers];
    }

    /// <summary>Holds the scan for left-behind folders, as a save folder that does not answer would, until the gate is released; <see cref="Gate.Entered"/> says the scan began.</summary>
    public Gate HoldLeftovers() => _leftoverHold = new Gate();

    /// <summary>A point a held backup waits at.</summary>
    internal sealed class Gate
    {
        /// <summary>Completed when the backup has started and waits.</summary>
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>The backup continues once this completes.</summary>
        public TaskCompletionSource Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Lets the held backup go on.</summary>
        public void Release() => Released.TrySetResult();
    }
}
