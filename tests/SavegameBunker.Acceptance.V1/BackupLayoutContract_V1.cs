using SavegameBunker.Acceptance.Contracts;
using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V1;

/// <summary>Runs <see cref="BackupLayoutContract"/> against the v1 engine.</summary>
public sealed class BackupLayoutContract_V1 : BackupLayoutContract
{
    protected override IEngineDriver CreateDriver() => new V1Driver();

    protected override bool IsLegacy => true;
}
