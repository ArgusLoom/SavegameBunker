using SavegameBunker.Acceptance.Contracts;
using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V2;

/// <summary>Runs <see cref="BackupContract"/> against the v2 engine.</summary>
public sealed class BackupContract_V2 : BackupContract
{
    protected override IEngineDriver CreateDriver() => new V2Driver();

    protected override bool IsLegacy => false;
}
