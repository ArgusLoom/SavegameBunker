using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// Base of every contract class. A concrete subclass per engine supplies the driver, so a contract
/// names no engine type.
/// </summary>
public abstract class AcceptanceContract
{
    /// <summary>Creates the engine adapter this contract runs against.</summary>
    protected abstract IEngineDriver CreateDriver();
}
