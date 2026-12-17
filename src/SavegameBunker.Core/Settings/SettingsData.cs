using SavegameBunker.Core.Logging;

namespace SavegameBunker.Core.Settings;

/// <summary>
/// Where the main window was last, in device-independent units, as <c>windowState</c> in <c>settings.json</c> (APP-09).
/// </summary>
/// <param name="Left">The left edge; negative on a monitor left of the main one.</param>
/// <param name="Top">The top edge.</param>
/// <param name="Width">The width, at least 1.</param>
/// <param name="Height">The height, at least 1.</param>
/// <param name="Maximized">Whether the window was maximized; <paramref name="Left"/> to <paramref name="Height"/> then hold the restored bounds.</param>
public sealed record WindowPlacement(double Left, double Top, double Width, double Height, bool Maximized);

/// <summary>
/// The machine-level preferences of APP-09 and nothing else: window state, the last catalog and the log level.
/// Every member has a default, so a missing file, entry or value is never an error. The backup folder is not a
/// setting: it lives in the catalog (OD2).
/// </summary>
/// <param name="Window">The last window bounds, or null when none is known.</param>
/// <param name="LastGame">The id of the game last selected; counts as window state (G1).</param>
/// <param name="LastCatalog">The catalog opened last, offered as "Reopen" and never loaded by itself (OD2).</param>
/// <param name="LogLevel">The level of the file log; <see cref="Logging.LogLevel.Info"/> by default.</param>
public sealed record SettingsData(
    WindowPlacement? Window = null,
    string? LastGame = null,
    string? LastCatalog = null,
    LogLevel LogLevel = LogLevel.Info)
{
    /// <summary>What every entry falls back to.</summary>
    public static SettingsData Default { get; } = new();
}

/// <summary>
/// What <see cref="SettingsStore.LoadAsync"/> found.
/// </summary>
/// <param name="Data">The settings, with the default for every entry that is missing or invalid.</param>
/// <param name="Unparsable">
/// True when the file exists but is not a JSON object the strict parser accepts, or cannot be read. The store then
/// writes nothing, so a file the user is editing is never replaced (APP-09).
/// </param>
/// <param name="InvalidEntries">
/// The entries that were present but invalid and fell back to their default, by name (<c>windowState.width</c>, <c>logLevel</c>);
/// the App logs each one. Values are never named, so a path is not echoed.
/// </param>
public sealed record SettingsLoad(SettingsData Data, bool Unparsable, IReadOnlyList<string> InvalidEntries);
