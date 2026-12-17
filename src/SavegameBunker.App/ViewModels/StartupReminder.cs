using System.Globalization;
using System.Text;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;

namespace SavegameBunker.App.ViewModels;

/// <summary>One game the startup reminder names: its name and the size of its save data, when that is known.</summary>
/// <param name="Name">The name shown in the games list.</param>
/// <param name="Bytes">The size of the save data, or null when the check could not say.</param>
internal sealed record ReminderGame(string Name, long? Bytes);

/// <summary>
/// The startup reminder (UI-SPEC section 9, artboard 36; BHV-UI-194): at most one dialog per launch that names the games with play that
/// is not backed up, their size and the free space of the backup drive. It is a question and nothing else: no date is stored and
/// nothing is decided until Back up is pressed. The list is the dialog's scrolling box, so forty games stay readable.
/// </summary>
internal static class StartupReminder
{
    /// <summary>The id of the accent button that starts the bulk run.</summary>
    public const string BackUpId = "backup";

    /// <summary>The id of the dismissing button.</summary>
    public const string NotNowId = "notnow";

    /// <summary>Builds the dialog for <paramref name="games"/>; <paramref name="drive"/> and <paramref name="freeBytes"/> may be unknown.</summary>
    /// <param name="games">The games that need a backup, in list order; at least one.</param>
    /// <param name="drive">The drive of the backup folder as shown to the player ("E:"), or null.</param>
    /// <param name="freeBytes">The free space of that drive, or null.</param>
    /// <param name="culture">The culture of the numbers.</param>
    public static DialogRequest For(IReadOnlyList<ReminderGame> games, string? drive, long? freeBytes, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(games);
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentOutOfRangeException.ThrowIfZero(games.Count);
        bool one = games.Count == 1;
        long total = games.Sum(game => game.Bytes ?? 0);
        string size = SizeFormat.Describe(total, culture);
        string note = freeBytes is { } free && drive is { Length: > 0 }
            ? Format(Strings.Reminder_NoteFree, size, SizeFormat.Describe(free, culture), drive)
            : Format(Strings.Reminder_Note, size);
        return new DialogRequest(
            one ? Strings.Band_Needs_One : Format(Strings.Band_Needs_Many, games.Count.ToString(culture)),
            DialogSeverity.Info,
            [one ? Strings.Reminder_Body_One : Strings.Reminder_Body_Many],
            [
                new DialogButton(BackUpId, one ? Strings.Band_BackUp_One : Format(Strings.Band_BackUp_Many, games.Count.ToString(culture)), IsDefault: true),
                new DialogButton(NotNowId, Strings.Reminder_NotNow, IsDismiss: true),
            ],
            Entries: [.. games.Select(game => game.Bytes is { } bytes ? Format(Strings.Reminder_Entry, game.Name, SizeFormat.Describe(bytes, culture)) : game.Name)],
            Note: note);
    }

    private static string Format(string template, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(template), arguments);
}
