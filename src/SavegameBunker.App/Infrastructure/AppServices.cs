using SavegameBunker.Core;
using SavegameBunker.Core.Logging;
using SavegameBunker.Core.Settings;

namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// What the composition root hands the window: the engine, the machine-level settings file and the file log, all built over the
/// same file seam and the same <see cref="AppLocations"/> (CONT-11), so a test that points the locations at a temp folder moves all
/// three there.
/// </summary>
/// <param name="Engine">The engine every operation goes through.</param>
/// <param name="Settings">The reader and writer of <c>settings.json</c> (APP-09).</param>
/// <param name="Log">The file log (APP-10).</param>
internal sealed record AppServices(EngineServices Engine, SettingsStore Settings, FileLog Log);
