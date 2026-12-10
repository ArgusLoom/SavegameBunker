using SavegameBunker.Core;

namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// The App side of the one wiring function (CONT-11): it supplies what only the App can know, the
/// machine's Known Folders, and lets <see cref="EngineServices.Create"/> build everything else.
/// </summary>
/// <remarks>Plan 02-12 widens <see cref="CreateEngine"/> with the final <c>EngineServices.Create</c> arguments.</remarks>
internal static class AppComposition
{
    /// <summary>Builds the engine over this machine's Known Folders.</summary>
    internal static EngineServices CreateEngine() => EngineServices.Create(KnownFolders.Read());
}
