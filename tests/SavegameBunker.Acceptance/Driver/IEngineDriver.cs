namespace SavegameBunker.Acceptance.Driver;

/// <summary>Which engine a driver adapts.</summary>
public enum DriverKind
{
    V1,
    V2,
}

/// <summary>The behaviour slices contracts are grouped into; the skip gate reports per slice.</summary>
public enum Slice
{
    Paths,
    Catalog,
    Backup,
    Status,
    Scan,
    Restore,
}

/// <summary>
/// The single seam between engine-neutral contract tests and an engine. The test project owns
/// this interface and its neutral types, so no v1 or v2 type can leak into a contract. It is the
/// composition of the six slice interfaces plus the three members every slice shares.
/// </summary>
public interface IEngineDriver : IPathsDriver, ICatalogDriver, IBackupDriver, IStatusDriver, IScanDriver, IRestoreDriver
{
    /// <summary>Which engine this driver adapts.</summary>
    DriverKind Kind { get; }

    /// <summary>
    /// The folder locations this engine expands path templates from. V1 reads the real machine
    /// (it has no folder seam), so a contract compares against these values and never against the
    /// machine itself.
    /// </summary>
    KnownFolderValues Folders { get; }

    /// <summary>
    /// Returns once a backup taken now gets a different timestamp from every earlier one. This is
    /// how a contract makes two archives distinguishable without sleeping in the test: V1 waits for
    /// the wall clock, V2 will advance a fake one.
    /// </summary>
    Task NextBackupMomentAsync();
}
