namespace SavegameBunker.Core.Paths;

/// <summary>
/// The well-known folder locations path templates expand from. The App resolves them from the
/// machine (ARCH-07) and hands them in; Core never reads the machine, so the same input gives the
/// same output on every host and a test supplies a synthetic set.
/// </summary>
/// <param name="Documents">The Documents folder, which OneDrive Known Folder Move may have relocated; null when it cannot be resolved.</param>
/// <param name="SavedGames">The Saved Games folder; null when it cannot be resolved.</param>
/// <param name="AppData">The roaming application data folder.</param>
/// <param name="LocalAppData">The local application data folder.</param>
/// <param name="UserProfile">The user profile folder.</param>
/// <remarks>
/// <paramref name="Documents"/> and <paramref name="SavedGames"/> are nullable because an
/// unresolvable known folder is data, not an empty string: an empty value would produce a rootless
/// path that reads as "not absolute" instead of naming the folder Windows could not resolve.
/// </remarks>
public sealed record KnownFolderValues(
    string? Documents,
    string? SavedGames,
    string AppData,
    string LocalAppData,
    string UserProfile);
