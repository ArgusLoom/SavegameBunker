using SavegameBunker.Core.Domain;

namespace SavegameBunker.Core.Layout;

/// <summary>How a save folder and a backup-side folder overlap (CAT-03).</summary>
public enum OverlapRelation
{
    /// <summary>The backup folder is the save folder or lies inside it, so a backup would pack its own archives.</summary>
    SaveFolderContainsBackup,

    /// <summary>The save folder lies inside the backup folder, so a restore swap would run inside the archives.</summary>
    SaveFolderInsideBackup,
}

/// <summary>
/// Whether one game's save folder overlaps the backup root or an archive folder, compared on resolved
/// paths: Disjoint, Overlap or Unknown (CAT-04). Unknown is never read as Disjoint: an action refuses
/// on it, and only a load or a save, which move no save data, may continue past it.
/// </summary>
/// <remarks>
/// A closed union in the shape of <c>EnsureBackupResult</c>: the base constructor is
/// <c>private protected</c> and the case constructors internal, so no caller can build a verdict the
/// checker did not reach, and <see cref="Match{T}"/> takes one function per case, so a new case breaks
/// every consumer at compile time.
/// </remarks>
public abstract class LayoutVerdict
{
    private protected LayoutVerdict()
    {
    }

    /// <summary>Calls the function for this verdict's case and returns its result.</summary>
    public abstract T Match<T>(
        Func<LayoutDisjoint, T> disjoint,
        Func<LayoutOverlap, T> overlap,
        Func<LayoutUnknown, T> unknown);
}

/// <summary>The save folder neither contains nor lies inside the backup root or any archive folder.</summary>
public sealed class LayoutDisjoint : LayoutVerdict
{
    internal LayoutDisjoint()
    {
    }

    /// <inheritdoc />
    public override T Match<T>(
        Func<LayoutDisjoint, T> disjoint,
        Func<LayoutOverlap, T> overlap,
        Func<LayoutUnknown, T> unknown)
    {
        ArgumentNullException.ThrowIfNull(disjoint);
        return disjoint(this);
    }
}

/// <summary>
/// The save folder and a backup-side folder overlap. The folders keep the spelling the catalog used,
/// not the resolved form, so a message names them the way the user wrote them.
/// </summary>
public sealed class LayoutOverlap : LayoutVerdict
{
    internal LayoutOverlap(OverlapRelation relation, string saveFolder, string backupFolder)
    {
        Relation = relation;
        SaveFolder = saveFolder;
        BackupFolder = backupFolder;
    }

    /// <summary>Which folder contains which; equal folders count as "contains".</summary>
    public OverlapRelation Relation { get; }

    /// <summary>The game's save folder as resolved from its template, before link resolution.</summary>
    public string SaveFolder { get; }

    /// <summary>The backup root or archive folder it overlaps, before link resolution.</summary>
    public string BackupFolder { get; }

    /// <inheritdoc />
    public override T Match<T>(
        Func<LayoutDisjoint, T> disjoint,
        Func<LayoutOverlap, T> overlap,
        Func<LayoutUnknown, T> unknown)
    {
        ArgumentNullException.ThrowIfNull(overlap);
        return overlap(this);
    }
}

/// <summary>
/// A path could not be resolved in time or at all (a dead share, access denied, a link cycle), so the
/// overlap is not known. Fail closed: an action refuses on it (CAT-04).
/// </summary>
public sealed class LayoutUnknown : LayoutVerdict
{
    internal LayoutUnknown(string path) => Path = path;

    /// <summary>
    /// The path that could not be resolved, in the catalog's spelling; the game id when the save folder
    /// template itself did not expand, because then there is no path to name.
    /// </summary>
    public string Path { get; }

    /// <inheritdoc />
    public override T Match<T>(
        Func<LayoutDisjoint, T> disjoint,
        Func<LayoutOverlap, T> overlap,
        Func<LayoutUnknown, T> unknown)
    {
        ArgumentNullException.ThrowIfNull(unknown);
        return unknown(this);
    }
}

/// <summary>One game as the layout check sees it.</summary>
/// <param name="Id">The game's id; its archive folder is <c>&lt;backup root&gt;/&lt;id&gt;</c>.</param>
/// <param name="SaveFolder">The save folder expanded from its template, or null when the template did not expand.</param>
public sealed record LayoutGame(GameId Id, string? SaveFolder);

/// <summary>The verdict for one game, as a load reports it.</summary>
/// <param name="Id">The game.</param>
/// <param name="Verdict">Whether its save folder overlaps the backup side.</param>
public sealed record GameLayout(GameId Id, LayoutVerdict Verdict);
