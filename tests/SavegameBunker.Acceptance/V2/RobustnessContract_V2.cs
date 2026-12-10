using SavegameBunker.Acceptance.Contracts;
using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V2;

/// <summary>Runs <see cref="RobustnessContract"/> against the v2 engine.</summary>
public sealed class RobustnessContract_V2 : RobustnessContract
{
    protected override IEngineDriver CreateDriver() => new V2Driver();

    protected override bool IsLegacy => false;
}
