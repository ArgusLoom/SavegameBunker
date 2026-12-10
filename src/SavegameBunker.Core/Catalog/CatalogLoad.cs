using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Catalog;

/// <summary>
/// What loading a catalog produced. Loading never throws: startup has no fatal path, so a catalog
/// that cannot be used is reported into the running window through <see cref="Fatal"/> (CAT-01).
/// </summary>
public sealed class CatalogLoad
{
    internal CatalogLoad(
        string path,
        bool seeded,
        OperationError? fatal,
        CatalogData data,
        IReadOnlyList<CatalogProblem> problems,
        IReadOnlyList<GameLayout> layout)
    {
        Path = path;
        Seeded = seeded;
        Fatal = fatal;
        Data = data;
        Problems = problems;
        Layout = layout;
    }

    /// <summary>The catalog path as given, which is what the user recognises in a message.</summary>
    public string Path { get; }

    /// <summary>True when the file was absent and this load wrote the commented template (CAT-01).</summary>
    public bool Seeded { get; }

    /// <summary>
    /// Why the catalog cannot be used at all, or null. A fatal load has no games, and every save on it
    /// is refused, so a file the user may have hand-edited is never written over (D-07).
    /// </summary>
    public OperationError? Fatal { get; }

    /// <summary>The valid games and the backup root template; empty games on a fatal load.</summary>
    public CatalogData Data { get; }

    /// <summary>The entries that were dropped and the backup root that does not expand.</summary>
    public IReadOnlyList<CatalogProblem> Problems { get; }

    /// <summary>
    /// The overlap verdict for each valid game (CAT-03). A load reports an overlapping or unchecked game here
    /// and still loads it; only an action refuses on Overlap or Unknown (CAT-04). Empty on a fatal load.
    /// </summary>
    public IReadOnlyList<GameLayout> Layout { get; }

    internal static CatalogLoad FatalLoad(string path, OperationError error) =>
        new(path, false, error, new CatalogData(null, []), [], []);
}
