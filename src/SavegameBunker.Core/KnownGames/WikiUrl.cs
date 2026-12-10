namespace SavegameBunker.Core.KnownGames;

/// <summary>
/// Builds and allowlists the PCGamingWiki search URL (BHV-UI-043). Copied from v1 (ARCH-07).
/// </summary>
/// <remarks>
/// Opening the URL is the App's job, through <c>IDialogService.OpenHttps</c>: Core only builds the
/// string and says whether it may be opened, and never starts a process. The host prefix is a fixed
/// constant and the display name enters only as a percent-encoded query value, so typed text cannot
/// change the scheme, the host or the path (T-02-29).
/// </remarks>
public static class WikiUrl
{
    /// <summary>The only scheme and host a wiki link may point at.</summary>
    public const string HostPrefix = "https://www.pcgamingwiki.com/";

    /// <summary>
    /// True only for https URLs on www.pcgamingwiki.com (OrdinalIgnoreCase). Null, blank, http and
    /// any other host are refused, so a caller cannot be pointed at an executable or another site.
    /// </summary>
    /// <remarks>
    /// Not named in the plan's artifact list: three of the four ported v1 tests assert it, and the
    /// App's OpenHttps needs the same allowlist next to the builder it guards.
    /// </remarks>
    public static bool IsAllowed(string? url) =>
        !string.IsNullOrWhiteSpace(url)
        && url.StartsWith(HostPrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The search URL for the typed display name, trimmed and percent-encoded. The caller must not
    /// pass blank input: the command's CanExecute already refuses that.
    /// </summary>
    public static string ForGame(string displayName)
    {
        ArgumentNullException.ThrowIfNull(displayName);
        return HostPrefix + "w/index.php?search=" + Uri.EscapeDataString(displayName.Trim());
    }
}
