using SavegameBunker.Acceptance.Contracts;
using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V1;

/// <summary>Runs <see cref="BackupContract"/> against the v1 engine.</summary>
public sealed class BackupContract_V1 : BackupContract
{
    protected override IEngineDriver CreateDriver() => new V1Driver();

    protected override bool IsLegacy => true;
}
