using SavegameBunker.Acceptance.Contracts;
using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V1;

/// <summary>Runs <see cref="RobustnessContract"/> against the v1 engine.</summary>
public sealed class RobustnessContract_V1 : RobustnessContract
{
    protected override IEngineDriver CreateDriver() => new V1Driver();

    protected override bool IsLegacy => true;
}
