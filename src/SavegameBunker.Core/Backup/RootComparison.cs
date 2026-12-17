using SavegameBunker.Core.Domain;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// What a new backup folder lacks compared with the old one (G17): the figures the copy offer shows and the answer to
/// whether to make an offer at all.
/// </summary>
/// <remarks>
/// An archive counts as present when the new folder holds a file of the same name in the same game's folder, whatever its
/// bytes: the copy never replaces a file, so a same-named archive with other contents is neither offered nor overwritten.
/// Names compare with the store's own file-name rule, which ignores case. A comparison reads folders and creates nothing.
/// </remarks>
/// <param name="From">What the old folder is: a root that is not there lists nothing, and the other members are then zero.</param>
/// <param name="TotalArchives">How many archives the old folder holds for the requested games.</param>
/// <param name="TotalBytes">The size of those archives together.</param>
/// <param name="GamesWithArchives">For how many of the requested games the old folder holds at least one archive.</param>
/// <param name="MissingArchives">How many of them the new folder lacks; 0 means no copy is offered.</param>
/// <param name="MissingBytes">The size of the archives the new folder lacks.</param>
/// <param name="Unreadable">
/// The games whose old archive folder could not be listed. They are named instead of being counted as empty, because
/// "cannot look" is not "nothing there".
/// </param>
public sealed record RootComparison(
    BackupRootPresence From,
    int TotalArchives,
    long TotalBytes,
    int GamesWithArchives,
    int MissingArchives,
    long MissingBytes,
    IReadOnlyList<GameId> Unreadable);
