using SavegameBunker.App.Properties;
using SavegameBunker.Core.KnownGames;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// Opens the PCGamingWiki search for a game, the same way for Add a game and Change save folder (APP-13, BHV-UI-043). v1 threw the
/// answer away; here a search that did not open is said in the dialog that asked for it.
/// </summary>
internal static class WikiLookup
{
    /// <summary>Opens the search for <paramref name="gameName"/>; the line for the dialog when it did not open, else null.</summary>
    public static string? Open(IShellPlatform platform, string gameName)
    {
        OpenResult result = platform.OpenHttps(WikiUrl.ForGame(gameName));
        return result.Outcome switch
        {
            OpenOutcome.NotFound => Strings.Wiki_Refused,
            OpenOutcome.Failed => ShellViewModel.Format(Strings.Wiki_Failed, result.Detail ?? string.Empty),
            _ => null,
        };
    }
}
