using SavegameBunker.Acceptance.Contracts;
using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V2;

/// <summary>Runs <see cref="PathsContract"/> against the v2 engine.</summary>
public sealed class PathsContract_V2 : PathsContract
{
    protected override IEngineDriver CreateDriver() => new V2Driver();

    protected override bool IsLegacy => false;
}
