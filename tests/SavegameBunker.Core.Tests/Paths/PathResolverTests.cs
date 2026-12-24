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
        string documents = Path.Combine(Root, "Docum\u00E9nts");
        string nfdChild = Path.Combine(Root, "Docume\u0301nts", "Game");
        PathResolver resolver = ResolverWith(documents);

        string template = resolver.ToTemplate(nfdChild);

        Assert.Equal("%USERPROFILE%/Docume\u0301nts/Game", template);
    }

    // A variable name holds no path separator, so a percent sign on each side of one is literal text.
    // Without that rule ToTemplate wrote "%USERPROFILE%/100%/50%" and Resolve read "%/50%" as an unknown
    // variable (re-review WR-05).
    [Fact]
    public void A_folder_path_with_a_percent_sign_on_each_side_of_a_separator_round_trips()
    {
        string folder = Path.Combine(Root, "100%", "50%");
        PathResolver resolver = ResolverWith(Path.Combine(Root, "Documents"));

        string template = resolver.ToTemplate(folder);
        Result<string> result = resolver.Resolve(template, baseDirectory: null);

        Assert.Equal("%USERPROFILE%/100%/50%", template);
        Assert.True(result.IsSuccess, result.Error?.Code.ToString());
        Assert.Equal(folder, result.Value);
    }

    [Fact]
    public void An_absolute_template_with_percent_signs_in_two_segments_resolves_literally()
    {
        string folder = Path.Combine(Root, "a%b", "c%d");
        PathResolver resolver = ResolverWith(Path.Combine(Root, "Documents"));

        Result<string> result = resolver.Resolve(folder.Replace('\\', '/'), baseDirectory: null);

        Assert.True(result.IsSuccess, result.Error?.Code.ToString());
        Assert.Equal(folder, result.Value);
    }

    [Theory]
    [InlineData("%TEMP%/Game", "%TEMP%")]
    [InlineData("%ProgramFiles(x86)%/Game", "%ProgramFiles(x86)%")]
    public void A_separator_free_unknown_token_is_still_reported(string template, string token)
    {
        Result<string> result = ResolverWith(Path.Combine(Root, "Documents")).Resolve(template, baseDirectory: null);

        Assert.Equal(ErrorCode.PathUnresolvedVariable, result.Error?.Code);
        Assert.Equal([token], result.Error!.Arguments);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-031")]
    public void A_path_that_depends_on_the_current_directory_is_never_resolved_through_it()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: windows-paths drive letters exist only on Windows");
        }

        PathResolver resolver = ResolverWith(Path.Combine(Root, "Documents"));
        string drive = Environment.CurrentDirectory[..2];

        Assert.Equal(drive + @"\", resolver.Resolve(drive, baseDirectory: null).Value);
        Assert.Equal(drive + @"\", resolver.Resolve(drive, baseDirectory: Root).Value);
        Assert.Equal(ErrorCode.PathNotAbsolute, resolver.Resolve(drive + "saves", baseDirectory: null).Error?.Code);
        Assert.Equal(ErrorCode.PathNotAbsolute, resolver.Resolve(drive + "saves", baseDirectory: Root).Error?.Code);
        Assert.Equal(ErrorCode.PathNotAbsolute, resolver.Resolve("/saves", baseDirectory: null).Error?.Code);
    }
}
