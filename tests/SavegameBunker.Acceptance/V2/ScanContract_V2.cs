using SavegameBunker.Acceptance.Contracts;
using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V2;

/// <summary>Runs <see cref="ScanContract"/> against the v2 engine.</summary>
public sealed class ScanContract_V2 : ScanContract
{
    protected override IEngineDriver CreateDriver() => new V2Driver();

    protected override bool IsLegacy => false;
}
