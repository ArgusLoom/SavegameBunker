using System.Globalization;
using System.Text;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The words of the restore question (UI-SPEC section 9, BHV-UI-170): one function over what the engine tells, so the order of the
/// lines and the default button are decided in one place and a test reads the request, not a window.
/// </summary>
internal static class RestorePromptText
{
    /// <summary>The id of the button that confirms.</summary>
    public const string RestoreId = "restore";

    /// <summary>The id of the button that leaves one game out of a restore of several (UI-SPEC section 9).</summary>
    public const string SkipId = "skip";

    /// <summary>The id of the button that declines; in a restore of several it stops the whole run.</summary>
    public const string CancelId = "cancel";

    /// <summary>The question for one game.</summary>
    public static DialogRequest Single(RestorePrompt prompt, string gameName, DateTime nowLocal, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        ArgumentNullException.ThrowIfNull(gameName);
        ArgumentNullException.ThrowIfNull(culture);
        return new DialogRequest(
            Format(Strings.Restore_Prompt_Title, culture, gameName),
            DialogSeverity.Warning,
            Lines(prompt, nowLocal, culture),
            [
                new DialogButton(RestoreId, Strings.Restore_Button_Restore),
                new DialogButton(CancelId, Strings.Shell_Cancel, IsDefault: true, IsDismiss: true),
            ]);
    }

    // The order is the spec's: what is lost, the backup, the folder, the safety copy, the warning about the backup itself.
    private static List<string> Lines(RestorePrompt prompt, DateTime nowLocal, CultureInfo culture)
    {
        DateTime archiveUtc = prompt.Archive.Instant.UtcDateTime;
        List<string> lines = [];
        if (prompt.LiveNewestWriteUtc is { } live && live > archiveUtc)
        {
            lines.Add(Format(
                Strings.Restore_Prompt_Newer,
                culture,
                RelativeTimeFormat.Absolute(prompt.Archive.TakenAt, culture),
                ElapsedFormat.Describe(live - archiveUtc)));
        }

        lines.Add(Format(
            Strings.Restore_Prompt_Backup,
            culture,
            RelativeTimeFormat.Absolute(prompt.Archive.TakenAt, culture),
            RelativeTimeFormat.Describe(prompt.Archive.TakenAt, nowLocal, culture),
            SizeFormat.Describe(prompt.Archive.SizeBytes, culture)));
        lines.Add(string.Equals(prompt.SaveFolder, prompt.Target, StringComparison.OrdinalIgnoreCase)
            ? Format(Strings.Restore_Prompt_Replaces, culture, prompt.SaveFolder)
            : Format(Strings.Restore_Prompt_ReplacesLink, culture, prompt.SaveFolder, prompt.Target));
        lines.Add(prompt.LiveNewestWriteUtc is null ? Strings.Restore_Prompt_NoSaves : Strings.Restore_Prompt_SafetyCopy);
        if (prompt.ArchiveIsComplete == false)
        {
            lines.Add(Strings.Restore_Prompt_Incomplete);
        }

        if (prompt.ArchiveHasStaleManifest)
        {
            lines.Add(Strings.Restore_Prompt_StaleManifest);
        }

        return lines;
    }

    private static string Format(string template, CultureInfo culture, params object[] arguments) =>
        string.Format(culture, CompositeFormat.Parse(template), arguments);

    /// <summary>
    /// The question for game <paramref name="index"/> of <paramref name="total"/> in a restore of several games; <paramref name="nextName"/> is
    /// the game after it, or null. Cancel all is the default and the dismiss button, so Enter and Esc stop the run and not a game.
    /// </summary>
    public static DialogRequest Bulk(RestorePrompt prompt, string gameName, int index, int total, string? nextName, DateTime nowLocal, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        ArgumentNullException.ThrowIfNull(gameName);
        ArgumentNullException.ThrowIfNull(culture);
        List<string> body = Lines(prompt, nowLocal, culture);
        if (nextName is not null)
        {
            body.Add(Format(Strings.Restore_Prompt_Next, culture, nextName));
        }

        return new DialogRequest(
            Format(Strings.Restore_Prompt_TitleBulk, culture, gameName, index, total),
            DialogSeverity.Warning,
            body,
            [
                new DialogButton(RestoreId, Strings.Restore_Button_Restore),
                new DialogButton(SkipId, Strings.Restore_Button_Skip),
                new DialogButton(CancelId, Strings.Restore_Button_CancelAll, IsDefault: true, IsDismiss: true),
            ]);
    }
}
