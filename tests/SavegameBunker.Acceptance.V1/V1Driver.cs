using SavegameBunker.Acceptance.Driver;

namespace SavegameBunker.Acceptance.V1;

/// <summary>
/// Adapts the v1 engine to the neutral driver interfaces. This is the only place v1 knowledge
/// is encoded; contracts never see a v1 type.
/// </summary>
public sealed partial class V1Driver : IEngineDriver
{
    public DriverKind Kind => DriverKind.V1;
}
