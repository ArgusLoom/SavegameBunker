using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Catalog;

/// <summary>
/// The outcome of <see cref="CatalogSession.SaveAsync"/>: written, or refused with a code that says
/// why. Each refusal has its own code (D-01, D-06), so the App can tell an external edit apart from a
/// damaged list or an I/O error and word it accordingly (UI-SPEC §9).
/// </summary>
public sealed class CatalogSaveResult
{
    internal CatalogSaveResult(bool isSaved, OperationError? error, CatalogEdit? edit, IReadOnlyList<int> damagedLines)
    {
        IsSaved = isSaved;
        Error = error;
        Edit = edit;
        DamagedLines = damagedLines;
    }

    /// <summary>True when the catalog was written.</summary>
    public bool IsSaved { get; }

    /// <summary>Why nothing was written; null when <see cref="IsSaved"/> is true.</summary>
    public OperationError? Error { get; }

    /// <summary>The act the save carried out, handed back unchanged so a refusal can name it.</summary>
    public CatalogEdit? Edit { get; }

    /// <summary>
    /// The start lines of the damaged entries that blocked the save (D-06); empty for any other outcome.
    /// </summary>
    public IReadOnlyList<int> DamagedLines { get; }

    internal static CatalogSaveResult Saved(CatalogEdit? edit) => new(true, null, edit, []);

    internal static CatalogSaveResult Refused(OperationError error, CatalogEdit? edit) => new(false, error, edit, []);

    internal static CatalogSaveResult RefusedDamaged(OperationError error, CatalogEdit? edit, IReadOnlyList<int> lines) =>
        new(false, error, edit, lines);
}
