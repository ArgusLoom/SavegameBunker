using SavegameBunker.Acceptance.Contracts;
using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V2;

/// <summary>Runs <see cref="BackupLayoutContract"/> against the v2 engine.</summary>
public sealed class BackupLayoutContract_V2 : BackupLayoutContract
{
    protected override IEngineDriver CreateDriver() => new V2Driver();

    protected override bool IsLegacy => false;
}
