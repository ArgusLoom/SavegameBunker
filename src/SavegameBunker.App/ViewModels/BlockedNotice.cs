namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The one notice of a game that needs the player's hand (UI-SPEC section 6): an overlap of its save folder with the backup folder
/// (G2, APP-07), a save folder path that does not work on this PC (G7), or an overlap check that could not finish (G8).
/// </summary>
internal static class BlockedNotice
{
    /// <summary>The notice for <paramref name="state"/>, or null when the game needs none.</summary>
    /// <param name="state">The one state of the game; it already holds the order path error, overlap, can't check.</param>
    /// <param name="gameName">The game's display name.</param>
    internal static DetailNotice? For(GameState state, string gameName)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(gameName);
        return null;
    }
}
