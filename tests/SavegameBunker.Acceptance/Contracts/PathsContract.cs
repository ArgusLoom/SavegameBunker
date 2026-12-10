using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.Layouts;

namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// Path-template behaviours, asserted through the driver only. Each engine runs them through its
/// own concrete subclass. Expected folder values come from <see cref="IEngineDriver.Folders"/>,
/// never from the machine, so an engine that resolves folders another way (v2) is held to the
/// same assertions.
/// </summary>
public abstract class PathsContract : AcceptanceContract
{
    [Fact]
    [Trait("Behavior", "BHV-PATHS-001")]
    [Trait("Slice", "Paths")]
    public void Forward_and_back_slashes_resolve_identically()
    {
        if (Capabilities.WindowsPaths() is { } why) Assert.Skip(why);
        var driver = CreateDriver();

        var withSlashes = driver.Resolve("%APPDATA%/EldenRing/saves", null);
        var withBackslashes = driver.Resolve(@"%APPDATA%\EldenRing\saves", null);

        Assert.True(withSlashes.Ok);
        Assert.True(withBackslashes.Ok);
        Assert.Equal(withBackslashes.Path, withSlashes.Path);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-002")]
    [Trait("Slice", "Paths")]
    public void Resolves_documents_pseudo_variable()
    {
        if (Capabilities.WindowsPaths() is { } why) Assert.Skip(why);
        var driver = CreateDriver();
        var documents = RequireDocuments(driver);

        var result = driver.Resolve(@"%DOCUMENTS%\The Witcher 3", null);

        Assert.True(result.Ok);
        Assert.Null(result.Failure);
        Assert.Equal(Path.Combine(documents, "The Witcher 3"), result.Path);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-003")]
    [Trait("Slice", "Paths")]
    public void Resolves_savedgames_pseudo_variable()
    {
        if (Capabilities.WindowsPaths() is { } why) Assert.Skip(why);
        var driver = CreateDriver();
        var savedGames = RequireSavedGames(driver);

        var result = driver.Resolve(@"%SAVEDGAMES%\MyGame", null);

        Assert.True(result.Ok);
        Assert.Null(result.Failure);
        Assert.Equal(Path.Combine(savedGames, "MyGame"), result.Path);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-004")]
    [Trait("Slice", "Paths")]
    public void Forward_and_back_slashes_resolve_identically_for_savedgames()
    {
        if (Capabilities.WindowsPaths() is { } why) Assert.Skip(why);
        var driver = CreateDriver();

        var withSlashes = driver.Resolve("%SAVEDGAMES%/MyGame", null);
        var withBackslashes = driver.Resolve(@"%SAVEDGAMES%\MyGame", null);

        Assert.True(withSlashes.Ok);
        Assert.True(withBackslashes.Ok);
        Assert.Equal(withBackslashes.Path, withSlashes.Path);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-005")]
    [Trait("Slice", "Paths")]
    public void Savedgames_mixed_with_an_unknown_variable_is_still_reported_as_unresolved()
    {
        var driver = CreateDriver();

        var result = driver.Resolve(@"%SAVEDGAMES%\%NOT_A_REAL_VARIABLE%\saves", null);

        Assert.False(result.Ok);
        Assert.Null(result.Path);
        Assert.Equal(PathFailureKind.UnresolvedVariable, result.Failure);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-006")]
    [Trait("Slice", "Paths")]
    public void Resolves_standard_environment_variables()
    {
        if (Capabilities.WindowsPaths() is { } why) Assert.Skip(why);
        var driver = CreateDriver();

        var result = driver.Resolve(@"%APPDATA%\StardewValley\Saves", null);

        Assert.True(result.Ok);
        Assert.Equal(Path.Combine(driver.Folders.AppData, "StardewValley", "Saves"), result.Path);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-007")]
    [Trait("Slice", "Paths")]
    public void Unknown_variable_is_reported_instead_of_becoming_a_relative_path()
    {
        // v1's old implementation handed this to Path.GetFullPath, which produced an
        // absolute-looking path under the application directory.
        var driver = CreateDriver();

        var result = driver.Resolve(@"%NOT_A_REAL_VARIABLE%\saves", null);

        Assert.False(result.Ok);
        Assert.Null(result.Path);
        Assert.Equal(PathFailureKind.UnresolvedVariable, result.Failure);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-008")]
    [Trait("Slice", "Paths")]
    public void Process_environment_variables_outside_the_documented_five_are_not_expanded()
    {
        // A general environment expansion would silently expand %TEMP% (or any other process
        // variable) even though it is not part of the catalog's documented variable set.
        // %TEMP% is guaranteed to be set on every Windows machine, so this is deterministic.
        var driver = CreateDriver();

        var result = driver.Resolve(@"%TEMP%\saves", null);

        Assert.False(result.Ok);
        Assert.Null(result.Path);
        Assert.Equal(PathFailureKind.UnresolvedVariable, result.Failure);
        Assert.Equal("%TEMP%", result.Subject);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-009")]
    [Trait("Slice", "Paths")]
    public void A_literal_percent_sign_in_a_path_is_not_mistaken_for_an_unresolved_variable()
    {
        var driver = CreateDriver();

        var result = driver.Resolve(@"%APPDATA%\100% saves", null);

        Assert.True(result.Ok);
        Assert.Null(result.Failure);
        Assert.EndsWith(@"100% saves", result.Path, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-010")]
    [Trait("Slice", "Paths")]
    public void Relative_template_without_a_base_directory_is_rejected()
    {
        var driver = CreateDriver();

        var result = driver.Resolve(@"some\relative\path", null);

        Assert.False(result.Ok);
        Assert.Equal(PathFailureKind.NotAbsolute, result.Failure);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-011")]
    [Trait("Slice", "Paths")]
    public void Relative_template_resolves_against_the_base_directory()
    {
        var driver = CreateDriver();
        var baseDir = Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar);

        var result = driver.Resolve("SavegameBunkerBackups", baseDir);

        Assert.True(result.Ok);
        Assert.Equal(Path.Combine(baseDir, "SavegameBunkerBackups"), result.Path);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-012")]
    [Trait("Slice", "Paths")]
    public void Absolute_template_ignores_the_base_directory()
    {
        if (Capabilities.WindowsPaths() is { } why) Assert.Skip(why);
        var driver = CreateDriver();

        var result = driver.Resolve(@"E:/SavegameBunkerBackups", @"C:\somewhere\else");

        Assert.True(result.Ok);
        Assert.Equal(@"E:\SavegameBunkerBackups", result.Path);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Behavior", "BHV-PATHS-013")]
    [Trait("Slice", "Paths")]
    public void Empty_template_is_rejected(string? template)
    {
        var driver = CreateDriver();

        var result = driver.Resolve(template, null);

        Assert.False(result.Ok);
        Assert.Equal(PathFailureKind.Empty, result.Failure);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-014")]
    [Trait("Slice", "Paths")]
    public void ToTemplate_folder_directly_under_documents_returns_the_documents_template()
    {
        var driver = CreateDriver();
        var absolute = Path.Combine(RequireDocuments(driver), "The Witcher 3", "gamesaves");

        var template = driver.ToTemplate(absolute);

        Assert.Equal("%DOCUMENTS%/The Witcher 3/gamesaves", template);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-015")]
    [Trait("Slice", "Paths")]
    public void ToTemplate_documents_root_itself_returns_the_bare_token_with_no_trailing_separator()
    {
        var driver = CreateDriver();

        var template = driver.ToTemplate(RequireDocuments(driver));

        Assert.Equal("%DOCUMENTS%", template);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-016")]
    [Trait("Slice", "Paths")]
    public void ToTemplate_folder_under_appdata_returns_the_appdata_template()
    {
        var driver = CreateDriver();
        var absolute = Path.Combine(driver.Folders.AppData, "StardewValley", "Saves");

        var template = driver.ToTemplate(absolute);

        Assert.Equal("%APPDATA%/StardewValley/Saves", template);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-017")]
    [Trait("Slice", "Paths")]
    public void ToTemplate_longest_matching_root_wins_when_two_candidates_both_match()
    {
        // %APPDATA% normally lives under %USERPROFILE%, so a folder directly under AppData must
        // template against the longer, more specific root rather than the profile root. On a machine
        // that redirects AppData out of the profile there is no second candidate, so the test skips.
        var driver = CreateDriver();
        var appData = driver.Folders.AppData;
        RequireInsideProfile(driver, appData, "AppData");

        var template = driver.ToTemplate(appData);

        Assert.Equal("%APPDATA%", template);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-018")]
    [Trait("Slice", "Paths")]
    public void ToTemplate_sibling_directory_sharing_a_prefix_is_not_templated_against_documents()
    {
        var driver = CreateDriver();
        var lookalike = RequireDocuments(driver) + "Backup";

        var template = driver.ToTemplate(lookalike);

        // Must never wrongly match %DOCUMENTS% via a bare prefix check. It may legitimately match
        // a different candidate root (e.g. %USERPROFILE%, if Documents lives directly under it) -
        // what matters is that the result round-trips back to the exact original absolute path,
        // which a dropped directory-separator boundary check would corrupt.
        Assert.DoesNotContain("%DOCUMENTS%", template, StringComparison.Ordinal);
        var resolved = driver.Resolve(template, null);
        Assert.True(resolved.Ok);
        Assert.Null(resolved.Failure);
        Assert.Equal(Path.GetFullPath(lookalike), resolved.Path);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-019")]
    [Trait("Slice", "Paths")]
    public void ToTemplate_path_outside_every_known_root_returns_an_absolute_path_with_forward_slashes()
    {
        if (Capabilities.WindowsPaths() is { } why) Assert.Skip(why);
        var driver = CreateDriver();

        var template = driver.ToTemplate(@"D:\SomeGame\saves");

        Assert.Equal("D:/SomeGame/saves", template);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-020")]
    [Trait("Slice", "Paths")]
    public void ToTemplate_keeps_a_drive_root_a_root()
    {
        if (Capabilities.WindowsPaths() is { } why) Assert.Skip(why);
        // v1 once trimmed E:\ to E:, which Windows reads as the current directory on that drive
        // rather than its root.
        var driver = CreateDriver();

        var template = driver.ToTemplate(@"E:\");

        Assert.Equal("E:/", template);
        var resolved = driver.Resolve(template, null);
        Assert.True(resolved.Ok);
        Assert.Null(resolved.Failure);
        Assert.Equal(@"E:\", resolved.Path);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-021")]
    [Trait("Slice", "Paths")]
    public void ToTemplate_output_round_trips_through_TryResolve()
    {
        var driver = CreateDriver();
        var absolute = Path.Combine(RequireDocuments(driver), "RoundTripGame", "saves");

        var template = driver.ToTemplate(absolute);

        var resolved = driver.Resolve(template, null);
        Assert.True(resolved.Ok);
        Assert.Null(resolved.Failure);
        Assert.Equal(Path.GetFullPath(absolute), resolved.Path);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-022")]
    [Trait("Slice", "Paths")]
    public void ToTemplate_folder_under_saved_games_returns_the_savedgames_template()
    {
        var driver = CreateDriver();
        var absolute = Path.Combine(RequireSavedGames(driver), "CD Projekt Red", "Cyberpunk 2077");

        var template = driver.ToTemplate(absolute);

        Assert.Equal("%SAVEDGAMES%/CD Projekt Red/Cyberpunk 2077", template);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-023")]
    [Trait("Slice", "Paths")]
    public void ToTemplate_savedgames_root_itself_returns_the_bare_token_with_no_trailing_separator()
    {
        var driver = CreateDriver();

        var template = driver.ToTemplate(RequireSavedGames(driver));

        Assert.Equal("%SAVEDGAMES%", template);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-024")]
    [Trait("Slice", "Paths")]
    public void ToTemplate_savedgames_wins_over_userprofile_when_both_match()
    {
        var driver = CreateDriver();
        var savedGames = RequireSavedGames(driver);
        RequireInsideProfile(driver, savedGames, "Saved Games");

        var template = driver.ToTemplate(savedGames);

        Assert.Equal("%SAVEDGAMES%", template);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-025")]
    [Trait("Slice", "Paths")]
    public void ToTemplate_documents_wins_over_userprofile_when_both_match()
    {
        var driver = CreateDriver();
        var documents = RequireDocuments(driver);
        RequireInsideProfile(driver, documents, "Documents");

        var template = driver.ToTemplate(documents);

        Assert.Equal("%DOCUMENTS%", template);
    }

    [Fact]
    [Trait("Behavior", "BHV-PATHS-026")]
    [Trait("Slice", "Paths")]
    public void Savedgames_template_round_trips_through_TryResolve()
    {
        var driver = CreateDriver();
        var absolute = Path.Combine(RequireSavedGames(driver), "RoundTripGame", "saves");

        var template = driver.ToTemplate(absolute);

        var resolved = driver.Resolve(template, null);
        Assert.True(resolved.Ok);
        Assert.Null(resolved.Failure);
        Assert.Equal(Path.GetFullPath(absolute), resolved.Path);
    }

    [Theory]
    [InlineData(@"E:\Saves\X", @"E:\")]
    [InlineData(@"E:\Saves", @"E:\")]
    [InlineData(@"E:\", @"E:\")]
    [InlineData(@"E:\Saves\X", @"E:\Saves")]
    [InlineData(@"E:\Saves\", @"E:\Saves")]
    [InlineData(@"e:\saves\x", @"E:\Saves")]
    [InlineData(@"E:/Saves/X", @"E:\Saves")]
    [InlineData(@"\\server\share\saves", @"\\server\share")]
    [InlineData(@"\\server\share\saves", @"\\server\share\")]
    [Trait("Behavior", "BHV-PATHS-027")]
    [Trait("Slice", "Paths")]
    public void IsSameOrInside_holds_for_a_folder_and_everything_below_it(string candidate, string parent)
    {
        if (Capabilities.WindowsPaths() is { } why) Assert.Skip(why);
        var driver = CreateDriver();

        Assert.True(driver.IsSameOrInside(candidate, parent));
    }

    [Theory]
    [InlineData(@"E:\xy", @"E:\x")]
    [InlineData(@"E:\", @"E:\Saves")]
    [InlineData(@"F:\Saves", @"E:\")]
    [InlineData(@"E:\Saves", @"E:\Saves\X")]
    [InlineData(@"\\server\share2", @"\\server\share")]
    [Trait("Behavior", "BHV-PATHS-028")]
    [Trait("Slice", "Paths")]
    public void IsSameOrInside_rejects_siblings_parents_and_prefix_lookalikes(string candidate, string parent)
    {
        if (Capabilities.WindowsPaths() is { } why) Assert.Skip(why);
        var driver = CreateDriver();

        Assert.False(driver.IsSameOrInside(candidate, parent));
    }

    // v1 pinned PathCompare.Normalize directly. That helper is internal and has no driver member,
    // so the same normalisation is observed through ToTemplate, which normalises its input first and
    // then only swaps the separator: a drive root keeps its separator, any other trailing one goes.
    [Theory]
    [InlineData(@"E:\", "E:/")]
    [InlineData(@"E:\Saves\", "E:/Saves")]
    [InlineData("E:/Saves", "E:/Saves")]
    [Trait("Behavior", "BHV-PATHS-029")]
    [Trait("Slice", "Paths")]
    public void Normalize_keeps_a_drive_root_and_trims_any_other_trailing_separator(string path, string expectedTemplate)
    {
        if (Capabilities.WindowsPaths() is { } why) Assert.Skip(why);
        var driver = CreateDriver();

        Assert.Equal(expectedTemplate, driver.ToTemplate(path));
    }

    [Theory]
    [InlineData("The Witcher 3: Wild Hunt", "the-witcher-3-wild-hunt")]
    [InlineData("  Cyberpunk 2077  ", "cyberpunk-2077")]
    [InlineData("Ōkami HD", "kami-hd")]
    [InlineData("!!!", "")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData("A -- B", "a-b")]
    [Trait("Behavior", "BHV-IDS-001")]
    [Trait("Slice", "Paths")]
    public void Derivation_produces_the_expected_id(string displayName, string expected)
    {
        var driver = CreateDriver();

        Assert.Equal(expected, driver.DeriveId(displayName));
    }

    [Theory]
    [InlineData("The Witcher 3: Wild Hunt")]
    [InlineData("  Cyberpunk 2077  ")]
    [InlineData("Ōkami HD")]
    [InlineData("!!!")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A -- B")]
    [Trait("Behavior", "BHV-IDS-002")]
    [Trait("Slice", "Paths")]
    public void Derivation_is_idempotent_because_a_derived_id_is_valid_input_to_itself(string displayName)
    {
        var driver = CreateDriver();

        var once = driver.DeriveId(displayName);
        var twice = driver.DeriveId(once);

        Assert.Equal(once, twice);
    }

    [Theory]
    [InlineData("witcher3")]
    [InlineData("a")]
    [InlineData("a-b")]
    [InlineData("2077")]
    [Trait("Behavior", "BHV-IDS-003")]
    [Trait("Slice", "Paths")]
    public void Well_formed_id_is_safe(string id)
    {
        var driver = CreateDriver();

        Assert.True(driver.IsSafeId(id));
    }

    [Theory]
    [InlineData("Witcher3")]
    [InlineData("../escape")]
    [InlineData("with space")]
    [InlineData("with_underscore")]
    [InlineData("wîtcher")]
    [Trait("Behavior", "BHV-IDS-004")]
    [Trait("Slice", "Paths")]
    public void Malformed_id_is_rejected_because_it_names_a_backup_folder(string id)
    {
        var driver = CreateDriver();

        Assert.False(driver.IsSafeId(id));
    }

    [Fact]
    [Trait("Behavior", "BHV-IDS-005")]
    [Trait("Slice", "Paths")]
    public void Empty_id_is_not_safe_because_it_names_no_folder_at_all()
    {
        var driver = CreateDriver();

        Assert.False(driver.IsSafeId(""));
    }

    [Theory]
    [InlineData("con")]
    [InlineData("prn")]
    [InlineData("aux")]
    [InlineData("nul")]
    [InlineData("com1")]
    [InlineData("com9")]
    [InlineData("lpt1")]
    [InlineData("lpt9")]
    [Trait("Behavior", "BHV-IDS-006")]
    [Trait("Slice", "Paths")]
    public void Windows_reserved_device_name_is_not_safe_even_though_it_passes_the_character_check(string id)
    {
        // A folder named "con" or "nul" cannot be created or addressed normally through Explorer or
        // most Win32 APIs, whatever backup root it sits under - and every one of these names is
        // otherwise well-formed by the a-z0-9- rule alone.
        var driver = CreateDriver();

        Assert.False(driver.IsSafeId(id));
    }

    [Theory]
    [InlineData("console")]
    [InlineData("nulled")]
    [InlineData("com10")]
    [InlineData("con-fig")]
    [Trait("Behavior", "BHV-IDS-007")]
    [Trait("Slice", "Paths")]
    public void Id_merely_containing_a_reserved_name_as_a_substring_is_still_safe(string id)
    {
        // The reserved-name check is an exact match on the whole id, not a substring scan - only
        // the literal device name itself is unsafe.
        var driver = CreateDriver();

        Assert.True(driver.IsSafeId(id));
    }

    // A machine may relocate Documents or Saved Games, or not resolve Saved Games at all (the reason the
    // pseudo-variables exist). That is a platform skip (CONVENTIONS section 3), not a failure of the engine.
    private static string RequireDocuments(IEngineDriver driver)
    {
        var documents = driver.Folders.Documents;
        if (documents is null)
            Assert.Skip("platform: known-folder Documents does not resolve on this machine");
        return documents;
    }

    private static string RequireSavedGames(IEngineDriver driver)
    {
        var savedGames = driver.Folders.SavedGames;
        if (savedGames is null)
            Assert.Skip("platform: known-folder Saved Games does not resolve on this machine");
        return savedGames;
    }

    // The ToTemplate precedence tests need the folder to lie inside the profile, or there is nothing to win over.
    private static void RequireInsideProfile(IEngineDriver driver, string folder, string name)
    {
        // Compared by relative path, not by string prefix: "C:\Users\Player2" is not inside "C:\Users\Player".
        var relative = Path.GetRelativePath(driver.Folders.UserProfile, folder);
        if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            Assert.Skip($"platform: known-folder {name} is outside the user profile on this machine");
    }
}
