using System.Globalization;
using System.IO;
using System.Text;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// What the window says at start about the games list it read (UI-SPEC section 9, G10): nothing, the report of damaged entries, or the
/// report of a list that could not be used. It decides from the load alone and writes nothing, so a file the player may have edited is
/// never touched (CAT-01, D-06).
/// </summary>
internal static class CatalogReport
{
    /// <summary>The id of the button that opens the games list in the editor; it leaves the dialog open.</summary>
    public const string OpenId = "open";

    /// <summary>The id of the button of the report of damaged entries that carries on with the games that loaded.</summary>
    public const string ContinueId = "continue";

    /// <summary>The id of the button of the report of an unusable list that only closes it.</summary>
    public const string CloseId = "close";

    /// <summary>
    /// The dialog for <paramref name="load"/>, or null when the list loaded without a damaged entry. A backup folder that does not expand is a
    /// problem of the load but no damaged entry: a save keeps its template, so nothing is skipped (D-06).
    /// </summary>
    /// <param name="load">What the load produced.</param>
    /// <param name="catalogPath">The games list file, whose name the texts show.</param>
    /// <param name="openGamesList">Opens the games list in the editor; run by the Open games list button.</param>
    public static DialogRequest? For(CatalogLoad load, string catalogPath, Action openGamesList)
    {
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(catalogPath);
        ArgumentNullException.ThrowIfNull(openGamesList);
        if (load.Fatal is { } fatal)
        {
            // Only a list that parses badly can be fixed in the editor; the other two causes are about the file or its folder.
            List<DialogButton> buttons = [];
            if (fatal.Code == ErrorCode.CatalogMalformed)
            {
                buttons.Add(OpenButton(openGamesList));
            }

            buttons.Add(new DialogButton(CloseId, Strings.Dialog_Close, IsDefault: true, IsDismiss: true));
            return new DialogRequest(Strings.Dialog_NotLoaded_Title, DialogSeverity.Warning, [Messages.Describe(fatal)], buttons);
        }

        CatalogProblem[] damaged = [.. load.Problems.Where(problem => problem.Kind != CatalogProblemKind.UnresolvableBackupRoot)];
        if (damaged.Length == 0)
        {
            return null;
        }

        CultureInfo culture = CultureInfo.CurrentCulture;
        string file = Path.GetFileName(catalogPath);
        int loaded = load.Data.Games.Count;
        string intro = damaged.Length == 1
            ? Format(Strings.Damaged_Intro_One, file)
            : Format(Strings.Damaged_Intro_Many, file, damaged.Length.ToString(culture));
        string others = loaded switch
        {
            0 => Strings.Damaged_Loaded_None,
            1 => Strings.Damaged_Loaded_One,
            _ => Format(Strings.Damaged_Loaded_Many, loaded.ToString(culture)),
        };
        string proceed = loaded switch
        {
            0 => Strings.Damaged_Continue_None,
            1 => Strings.Damaged_Continue_One,
            _ => Format(Strings.Damaged_Continue_Many, loaded.ToString(culture)),
        };
        return new DialogRequest(
            Strings.Dialog_Damaged_Title,
            DialogSeverity.Warning,
            [intro],
            [OpenButton(openGamesList), new DialogButton(ContinueId, proceed, IsDefault: true, IsDismiss: true)],
            Entries: [.. damaged.Select(problem => Line(problem, culture))],
            Note: others + " " + Format(Strings.Damaged_LeftAsIs, file));
    }

    /// <summary>The reason the window shows in place of the list when it could not be loaded, or null when it could.</summary>
    public static string? NotLoadedText(CatalogLoad load)
    {
        ArgumentNullException.ThrowIfNull(load);
        return load.Fatal is { } fatal ? Messages.Describe(fatal) : null;
    }

    /// <summary>
    /// The line under that reason: how to go on. Null for a malformed list, whose reason already says to fix it and choose Refresh, so the
    /// centre never says it twice.
    /// </summary>
    public static string? NotLoadedHint(CatalogLoad load)
    {
        ArgumentNullException.ThrowIfNull(load);
        return load.Fatal is { Code: not ErrorCode.CatalogMalformed } ? Strings.NotLoaded_Hint : null;
    }

    private static DialogButton OpenButton(Action openGamesList) =>
        new(OpenId, Strings.Dialog_OpenGamesList, Closes: false, Run: openGamesList);

    // "Line 14 — Ember Hollow: the save folder is missing"; the line is capitalised because it starts the sentence (artboard 37).
    private static string Line(CatalogProblem problem, CultureInfo culture)
    {
        string line = problem.Line is { } number
            ? Format(Strings.CatalogDamagedLine, number.ToString(culture))
            : Strings.CatalogDamagedLine_Unknown;
        string reason = Reason(problem.Kind);
        if (!string.IsNullOrWhiteSpace(problem.Subject))
        {
            reason = Format(Strings.Damaged_EntryNamed, problem.Subject, reason);
        }

        return Format(Strings.Damaged_Entry, char.ToUpper(line[0], culture) + line[1..], reason);
    }

    private static string Reason(CatalogProblemKind kind) => kind switch
    {
        CatalogProblemKind.DuplicateId => Strings.Damaged_Reason_DuplicateId,
        CatalogProblemKind.UnsafeId => Strings.Damaged_Reason_UnsafeId,
        CatalogProblemKind.MissingId => Strings.Damaged_Reason_MissingId,
        CatalogProblemKind.MissingDisplayName => Strings.Damaged_Reason_MissingDisplayName,
        CatalogProblemKind.MissingSaveDir => Strings.Damaged_Reason_MissingSaveDir,
        _ => Strings.Damaged_Reason_NullEntry,
    };

    private static string Format(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);
}
