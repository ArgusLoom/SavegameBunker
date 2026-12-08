using SavegameBunker.Acceptance.Contracts;
using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V1;

/// <summary>Runs <see cref="StatusContract"/> against the v1 engine.</summary>
public sealed class StatusContract_V1 : StatusContract
{
    protected override IEngineDriver CreateDriver() => new V1Driver();

    protected override bool IsLegacy => true;
}
