namespace SavegameBunker.Acceptance.Layouts;

/// <summary>
/// The OneDrive placeholder capability. A real placeholder needs the Windows Cloud Files API, and
/// creating one did not work on the research machine: registering a sync root succeeded, but
/// placeholder creation returned HRESULT 0x8007017C for every flag combination tried. Decision UD-2
/// keeps the layout unprovable on purpose: this probe always answers with a <c>platform:</c> reason
/// and calls no Cloud Files API, so a placeholder test is a visible skip rather than a fake. The gap
/// is listed in the wiki's layout-generators page and on the wishlist.
/// </summary>
internal static class CloudPlaceholderProbe
{
    /// <summary>The skip reason, also the message of the exception the generator throws.</summary>
    internal const string Reason =
        "platform: cloud-placeholder creation unproven (CfCreatePlaceholders returned 0x8007017C in research; see docs/wiki/concepts/layout-generators.md)";

    /// <summary>Always non-null by design (UD-2); the argument is accepted to match the other probes.</summary>
    internal static string? Probe(string dir) => Reason;
}
