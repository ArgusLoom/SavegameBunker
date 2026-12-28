using SavegameBunker.Core.KnownGames;

namespace SavegameBunker.App.ViewModels;

/// <summary>One known game as the suggestion list of Add a game shows it (UI-SPEC section 10, BHV-UI-259).</summary>
/// <param name="Game">The table entry.</param>
/// <param name="Name">Its display name.</param>
/// <param name="PathLine">The save folder, cut at its front, and whether it is there; null while this PC was not asked yet.</param>
/// <param name="Path">The whole save folder, for the tooltip; null when there is none to show.</param>
/// <param name="AliasLine">"also known as …" when the typed text matched an alias; else null.</param>
/// <param name="InYourList">Whether the games list already holds the game.</param>
internal sealed record SuggestionRow(KnownGame Game, string Name, string? PathLine, string? Path, string? AliasLine, bool InYourList)
{
    /// <summary>Whether taking the row does anything.</summary>
    public bool CanTake => !InYourList;

    /// <summary>What a screen reader is told of the item (BHV-UI-317).</summary>
    public override string ToString() => Name;
}
