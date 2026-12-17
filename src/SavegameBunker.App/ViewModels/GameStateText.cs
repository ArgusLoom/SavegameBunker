using System.Globalization;
using System.Text;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Backup;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The words of a <see cref="GameState"/>, as plain values: the list text, the detail line, the name of the icon
/// (a <c>SymbolRegular</c> member of UI-SPEC section 12.7, spelled out so a view model names no window type) and the
/// computed save-folder note. No view decides a word (APP-02), and "verified" and "protected" appear in none of them
/// (UI-SPEC section 3, OD16).
/// </summary>
internal static class GameStateText
{
    // Not shown for a state without an icon: Current shows a relative time, Not fully checked shows words only.
    private const string NoIcon = "";

    // The note names this many unreadable paths and counts the rest (G9).
    private const int NamedPaths = 5;

    /// <summary>The short form of the list column (UI-SPEC section 3).</summary>
    /// <param name="state">The state.</param>
    /// <param name="nowLocal">The clock's local wall clock, for relative times.</param>
    /// <param name="culture">The culture of the numbers and dates.</param>
    internal static string List(GameState state, DateTime nowLocal, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Kind switch
        {
            GameStateKind.Checking => Strings.State_Checking,
            GameStateKind.Current => state.LastBackupAt is { } at ? RelativeTimeFormat.Describe(at, nowLocal, culture) : string.Empty,
            GameStateKind.Changed => Strings.State_Changed_List,
            GameStateKind.Partial => Strings.State_Partial_List,
            GameStateKind.NotFullyChecked => Strings.State_NotFullyChecked_List,
            GameStateKind.Never => Strings.Row_NeverBackedUp,
            GameStateKind.NoSaves => Strings.State_NoSaves_List,
            GameStateKind.Unknown => state.LastBackupAt is { } last
                ? Format(Strings.State_Unknown_List, RelativeTimeFormat.Describe(last, nowLocal, culture))
                : Strings.State_Unknown_ListNoTime,
            GameStateKind.Attention => Strings.State_Attention_List,
            _ => throw new ArgumentOutOfRangeException(nameof(state), state.Kind, "A state without a list text."),
        };
    }

    /// <summary>The full form of the detail pane's status line (UI-SPEC section 3).</summary>
    /// <param name="state">The state.</param>
    /// <param name="nowLocal">The clock's local wall clock, for relative times.</param>
    /// <param name="culture">The culture of the numbers and dates.</param>
    internal static string Detail(GameState state, DateTime nowLocal, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(state);
        string? ago = state.LastBackupAt is { } at ? RelativeTimeFormat.Describe(at, nowLocal, culture) : null;
        return state.Kind switch
        {
            GameStateKind.Checking => Strings.State_Checking,
            GameStateKind.Current when state.RestoredBackupAt is { } restored =>
                Format(Strings.State_Current_Restored, RelativeTimeFormat.Date(restored, culture)),
            GameStateKind.Current => ago is null ? Strings.State_Current_DetailNoTime : Format(Strings.State_Current_Detail, ago),
            GameStateKind.Changed => ago is null ? Strings.State_Changed_DetailNoTime : Format(Strings.State_Changed_Detail, ago),
            GameStateKind.Partial => state.SkippedCount switch
            {
                null => Strings.State_Partial_Detail,
                1 => Strings.State_Partial_DetailFile,
                { } count => Format(Strings.State_Partial_DetailFiles, SizeFormat.Count(count, culture)),
            },
            GameStateKind.NotFullyChecked => ago is null
                ? Strings.State_NotFullyChecked_DetailNoTime
                : Format(Strings.State_NotFullyChecked_Detail, ago),
            GameStateKind.Never => Strings.Row_NeverBackedUp,
            GameStateKind.NoSaves => Strings.State_NoSaves_Detail,
            GameStateKind.Unknown => ago is null ? Strings.State_Unknown_DetailNoTime : Format(Strings.State_Unknown_Detail, ago),
            GameStateKind.Attention => Strings.State_Attention_Detail,
            _ => throw new ArgumentOutOfRangeException(nameof(state), state.Kind, "A state without a detail text."),
        };
    }

    /// <summary>
    /// The name of the Fluent icon of the state (UI-SPEC section 12.7), or the empty string for a state that shows none.
    /// </summary>
    /// <param name="state">The state.</param>
    internal static string IconName(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Kind switch
        {
            GameStateKind.Checking => "Clock24",
            GameStateKind.Current => NoIcon,
            GameStateKind.Changed => "RecordStop24",
            GameStateKind.Partial => "CircleHalfFill24",
            GameStateKind.NotFullyChecked => NoIcon,
            GameStateKind.Never => "Warning24",
            GameStateKind.NoSaves => "SubtractCircle24",
            GameStateKind.Unknown => "QuestionCircle24",
            GameStateKind.Attention => "Prohibited24",
            _ => throw new ArgumentOutOfRangeException(nameof(state), state.Kind, "A state without an icon."),
        };
    }

    /// <summary>
    /// The one computed note of the detail pane's facts (G13, BHV-UI-058), or null when there is none. Paths that could not
    /// be read win over "unusually large", and at most five of them are named, then "and n more" (G9).
    /// </summary>
    /// <param name="save">What the save folder walk saw.</param>
    /// <param name="culture">The culture of the count.</param>
    internal static string? Note(SaveSummary save, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(culture);

        if (save.Unreadable.Count > 0)
        {
            string names = string.Join(", ", save.Unreadable.Take(NamedPaths).Select(path => path.RelativePath));
            if (save.Unreadable.Count > NamedPaths)
                names = Format(Strings.Note_NamesAndMore, names, SizeFormat.Count(save.Unreadable.Count - NamedPaths, culture));

            return save.Unreadable.Count == 1
                ? Format(Strings.Note_UnreadablePath, names)
                : Format(Strings.Note_UnreadablePaths, SizeFormat.Count(save.Unreadable.Count, culture), names);
        }

        return save.Oversized ? Strings.Note_UnusuallyLarge : null;
    }

    private static string Format(string template, params object[] arguments) =>
        string.Format(CultureInfo.InvariantCulture, CompositeFormat.Parse(template), arguments);
}
