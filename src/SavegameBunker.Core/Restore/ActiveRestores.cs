namespace SavegameBunker.Core.Restore;

/// <summary>
/// The ids of the restores that are running in this process right now (RST-06, review of 05-04).
/// </summary>
/// <remarks>
/// In-process only. It exists so startup recovery (05-09) never acts on a journal whose restore is still running
/// here: the engine registers the restore id before it publishes the journal and unregisters it when the restore
/// ends, whichever way it ends. A journal left by a crashed process is never in it, so recovery still finds it.
/// One instance is built by <see cref="EngineServices"/> and shared by the restore engine and the recovery facade.
/// </remarks>
internal sealed class ActiveRestores
{
    private readonly object _gate = new();
    private readonly HashSet<string> _ids = new(StringComparer.Ordinal);

    /// <summary>Registers <paramref name="restoreId"/>; registering an id twice is harmless.</summary>
    public void Add(string restoreId)
    {
        ArgumentNullException.ThrowIfNull(restoreId);
        lock (_gate)
        {
            _ids.Add(restoreId);
        }
    }

    /// <summary>Unregisters <paramref name="restoreId"/>; an id that is not registered is ignored.</summary>
    public void Remove(string restoreId)
    {
        ArgumentNullException.ThrowIfNull(restoreId);
        lock (_gate)
        {
            _ids.Remove(restoreId);
        }
    }

    /// <summary>True while a restore with this id is registered.</summary>
    public bool Contains(string restoreId)
    {
        ArgumentNullException.ThrowIfNull(restoreId);
        lock (_gate)
        {
            return _ids.Contains(restoreId);
        }
    }
}
