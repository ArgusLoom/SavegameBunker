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
/// this interface and its neutral types, so no v1 or v2 type can leak into a contract; each
/// slice interface is added as the slice is ported.
/// </summary>
public interface IEngineDriver : IPathsDriver
{
    DriverKind Kind { get; }
}
