using System.Globalization;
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
    public static DialogRequest Single(RestorePrompt prompt, string gameName, DateTime nowLocal, CultureInfo culture) =>
        new(string.Empty, DialogSeverity.Warning, [], []);

    /// <summary>The question for game <paramref name="index"/> of <paramref name="total"/> in a restore of several; <paramref name="nextName"/> is the game after it, or null.</summary>
    public static DialogRequest Bulk(RestorePrompt prompt, string gameName, int index, int total, string? nextName, DateTime nowLocal, CultureInfo culture) =>
        new(string.Empty, DialogSeverity.Warning, [], []);
}
