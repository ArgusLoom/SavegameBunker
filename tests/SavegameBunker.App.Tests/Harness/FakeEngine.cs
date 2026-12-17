using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>
/// An <see cref="IShellEngine"/> for view-model tests: a real <see cref="OperationQueue"/>, so the queue's
/// state, ordering and fault handling are the real ones, and scripted results for everything behind it. A backup
/// can be held open with <see cref="Hold"/> so a test looks at the shell while an operation runs, with no sleeps.
/// </summary>
internal sealed class FakeEngine : IShellEngine
{
    private readonly TimeProvider _clock;
    private readonly CatalogLoad _catalog;
    private Gate? _hold;
    private int _backUpCalls;

    /// <summary>Creates the fake with one catalog game per entry of <paramref name="games"/> (id, display name).</summary>
    public FakeEngine(params (string Id, string Name)[] games)
    {
        _clock = TimeProvider.System;
        Queue = new OperationQueue(_clock);
        _catalog = new CatalogLoad(
            "C:/fake/games.json",
            seeded: false,
            fatal: null,
            new CatalogData("C:/fake/backups", [.. games.Select(game => new CatalogGame(game.Id, game.Name, "C:/fake/saves/" + game.Id))]),
            [],
            []);
    }

    /// <inheritdoc />
    public OperationQueue Queue { get; }

    /// <summary>The catalog <see cref="LoadCatalogAsync"/> returns.</summary>
    public CatalogLoad Catalog => _catalog;

    /// <summary>What a backup returns; by default a new archive named for the game.</summary>
    public Func<EnsureBackupRequest, EnsureBackupResult>? BackUpResult { get; set; }

    /// <summary>When set, a backup throws it instead of returning a result.</summary>
    public Exception? BackUpThrows { get; set; }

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

    /// <inheritdoc />
    public Task<CatalogLoad> LoadCatalogAsync(string path, CancellationToken cancellationToken) => Task.FromResult(_catalog);

    /// <inheritdoc />
    public async Task<EnsureBackupResult> BackUpAsync(EnsureBackupRequest request, IProgress<OperationProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Interlocked.Increment(ref _backUpCalls);
        if (_hold is { } hold)
        {
            hold.Entered.TrySetResult();
            await hold.Released.Task.WaitAsync(cancellationToken);
        }

        if (BackUpThrows is { } failure)
        {
            throw failure;
        }

        return BackUpResult?.Invoke(request) ?? Created(request.Game);
    }

    /// <inheritdoc />
    public ArchiveListing ListArchives(string? backupRoot, GameId game) => new(true, []);

    /// <inheritdoc />
    public Result<string> ResolveBackupRoot(CatalogLoad load) => Result.Ok("C:/fake/backups");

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
