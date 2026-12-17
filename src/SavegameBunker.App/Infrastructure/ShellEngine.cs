using SavegameBunker.App.ViewModels;
using SavegameBunker.Core;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Operations;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Progress;

namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// <see cref="IShellEngine"/> over the one <see cref="EngineServices"/> instance the composition root built.
/// It keeps the <see cref="CatalogSession"/>, because the session is the one catalog writer (CAT-05).
/// </summary>
internal sealed class ShellEngine : IShellEngine
{
    private readonly EngineServices _engine;
    private CatalogSession? _session;

    /// <summary>Creates the adapter over <paramref name="engine"/>.</summary>
    public ShellEngine(EngineServices engine)
    {
        ArgumentNullException.ThrowIfNull(engine);
        _engine = engine;
    }

    /// <inheritdoc />
    public OperationQueue Queue => _engine.Queue;

    /// <inheritdoc />
    public async Task<CatalogLoad> LoadCatalogAsync(string path, CancellationToken cancellationToken)
    {
        _session = await _engine.Catalog.OpenAsync(path, cancellationToken).ConfigureAwait(false);
        return _session.Current;
    }

    /// <inheritdoc />
    public Task<EnsureBackupResult> BackUpAsync(EnsureBackupRequest request, IProgress<OperationProgress>? progress, CancellationToken cancellationToken) =>
        _engine.Backup.EnsureBackupAsync(request, progress, cancellationToken);

    /// <inheritdoc />
    public ArchiveListing ListArchives(string? backupRoot, GameId game) => _engine.Archives.List(backupRoot, game);

    /// <inheritdoc />
    public Result<string> ResolveBackupRoot(CatalogLoad load)
    {
        ArgumentNullException.ThrowIfNull(load);
        return _engine.Catalog.ResolveBackupRoot(load.Data.BackupRootTemplate, load.Path);
    }
}
