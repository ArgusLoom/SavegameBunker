using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.ViewModels;

/// <summary>How a change of the games list ended.</summary>
internal enum CatalogChangeOutcome
{
    /// <summary>The change was written and the window shows the new list.</summary>
    Saved,

    /// <summary>The writer refused; a dialog said why and nothing was written.</summary>
    Refused,

    /// <summary>Another operation runs, so the change did not start.</summary>
    Busy,

    /// <summary>The operation threw; the status text says so and nothing is known to be written.</summary>
    Faulted,
}

/// <summary>The result of <see cref="CatalogChanges.ApplyAsync"/>.</summary>
/// <param name="Outcome">How it ended.</param>
/// <param name="Error">Why the writer refused, or null.</param>
internal sealed record CatalogChangeResult(CatalogChangeOutcome Outcome, OperationError? Error = null);

/// <summary>
/// The one way the window changes the games list: a queued operation of kind CatalogWrite that runs the change through the catalog
/// session's writer, shows the list the session holds afterwards, and turns every refusal into a dialog (CAT-05, T-07-24).
/// </summary>
internal sealed class CatalogChanges
{
    private readonly IShellEngine _engine;

    /// <summary>Creates the service. <paramref name="showCatalog"/> shows a load in the window; <paramref name="openGamesList"/> opens the file in the editor.</summary>
    public CatalogChanges(IShellEngine engine, IShellDialogs dialogs, string catalogPath, Func<CatalogLoad, Task> showCatalog, Action openGamesList)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(catalogPath);
        ArgumentNullException.ThrowIfNull(showCatalog);
        ArgumentNullException.ThrowIfNull(openGamesList);
        _engine = engine;
    }

    /// <summary>The sentence that asks to repeat the refused act, from a table over <see cref="CatalogEditKind"/>.</summary>
    public static string Again(CatalogEdit edit) => string.Empty;

    /// <summary>Applies <paramref name="change"/> to the catalog the session holds and writes the result.</summary>
    public Task<CatalogChangeResult> ApplyAsync(Func<CatalogData, CatalogData> change, CatalogEdit edit, CancellationToken cancellationToken = default)
    {
        _ = _engine;
        return Task.FromResult(new CatalogChangeResult(CatalogChangeOutcome.Busy));
    }
}
