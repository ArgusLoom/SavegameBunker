namespace SavegameBunker.Core.KnownGames;

/// <summary>
/// One row of the bundled known-games table: a display name, its aliases, and the
/// <c>saveDirTemplate</c> that fills the Add Game dialog when the user picks it.
/// </summary>
/// <remarks>
/// Copied from v1 (ARCH-07). The id is stored, not derived at runtime: it names the folder holding
/// the user's backups, and deriving it from an editable display string would change that folder's
/// name if the table entry were ever renamed. It stays a string so the embedded JSON needs no
/// converter; a test checks every shipped id against <see cref="Domain.GameId.IsValid"/>.
/// Property names bind case-insensitively to the JSON keys (<c>displayName</c>,
/// <c>saveDirTemplate</c>).
/// </remarks>
public sealed record KnownGame
{
    /// <summary>The stable id that names the game's backup folder.</summary>
    public string Id { get; init; } = "";

    /// <summary>The name shown to the user and matched by the lookup.</summary>
    public string DisplayName { get; init; } = "";

    /// <summary>Other names the game is known by, matched like the display name.</summary>
    public IReadOnlyList<string> Aliases { get; init; } = [];

    /// <summary>The save folder as a catalog path template (<c>%DOCUMENTS%/...</c>).</summary>
    public string SaveDirTemplate { get; init; } = "";
}
