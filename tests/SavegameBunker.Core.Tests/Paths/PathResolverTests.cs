using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Tests.Paths;

/// <summary>
/// v2 rules of <see cref="PathResolver"/> that the frozen acceptance contract does not reach. The
/// contract (BHV-PATHS-001..029) runs against v1 and v2 alike; these cases pin where v2 is stricter
/// than v1 without changing anything the contract asserts. Paths are built from the host's temp
/// folder so they hold on Windows and Linux.
/// </summary>
public sealed class PathResolverTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "sgb-resolver");

    private static PathResolver ResolverWith(string documents) => new(new KnownFolderValues(
        Documents: documents,
        SavedGames: Path.Combine(Root, "Saved Games"),
        AppData: Path.Combine(Root, "AppData"),
        LocalAppData: Path.Combine(Root, "LocalAppData"),
        UserProfile: Root));

    // BHV-PATHS-009 says a literal percent sign is not a variable. v1 searched for leftover %...% pairs
    // after substitution, so a known folder whose own name holds two percent signs failed a valid template.
    [Fact]
    public void A_known_folder_whose_name_holds_two_percent_signs_resolves()
    {
        string documents = Path.Combine(Root, "50% off", "100% saves");
        PathResolver resolver = ResolverWith(documents);

        Result<string> result = resolver.Resolve("%DOCUMENTS%/Game", baseDirectory: null);

        Assert.True(result.IsSuccess, result.Error?.Code.ToString());
        Assert.Equal(Path.Combine(documents, "Game"), result.Value);
    }

    [Fact]
    public void A_template_holding_an_unknown_variable_still_reports_that_variable()
    {
        PathResolver resolver = ResolverWith(Path.Combine(Root, "50% off"));

        Result<string> result = resolver.Resolve("%DOCUMENTS%/%TEMP%/Game", baseDirectory: null);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.PathUnresolvedVariable, result.Error!.Code);
        Assert.Equal(["%TEMP%"], result.Error.Arguments);
    }

    [Fact]
    public void A_known_folder_without_a_value_still_reports_its_token()
    {
        var resolver = new PathResolver(new KnownFolderValues(
            Documents: null,
            SavedGames: null,
            AppData: Path.Combine(Root, "AppData"),
            LocalAppData: Path.Combine(Root, "LocalAppData"),
            UserProfile: Root));

        Result<string> result = resolver.Resolve("%SAVEDGAMES%/Game", baseDirectory: null);

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.PathUnresolvedVariable, result.Error!.Code);
        Assert.Equal(["%SAVEDGAMES%"], result.Error.Arguments);
    }

    // ToTemplate compares ordinally ignoring case and deliberately not under NFC: NTFS keeps NFC and NFD
    // spellings as two different folders, so templating the NFD one against an NFC known folder would
    // resolve back to the other folder and break the round trip BHV-PATHS-021 requires.
    [Fact]
    public void ToTemplate_does_not_template_an_nfd_folder_against_an_nfc_known_folder()
    {
        // Both spellings sit inside the profile, so the NFD folder is templated against %USERPROFILE%
        // with its own spelling kept, not against %DOCUMENTS%.
        string documents = Path.Combine(Root, "Documénts");
        string nfdChild = Path.Combine(Root, "Documénts", "Game");
        PathResolver resolver = ResolverWith(documents);

        string template = resolver.ToTemplate(nfdChild);

        Assert.Equal("%USERPROFILE%/Documénts/Game", template);
    }
}
