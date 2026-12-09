using SavegameBunker.Acceptance.Contracts;
using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V1;

/// <summary>Runs <see cref="PathsContract"/> against the v1 engine.</summary>
public sealed class PathsContract_V1 : PathsContract
{
    protected override IEngineDriver CreateDriver() => new V1Driver();

    protected override bool IsLegacy => true;
}
