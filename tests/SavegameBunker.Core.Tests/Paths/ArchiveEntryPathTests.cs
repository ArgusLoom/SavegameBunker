using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Tests.Paths;

/// <summary>
/// CONT-03: <see cref="ArchiveEntryPath.Validate"/> refuses every entry name Windows could read as
/// something other than a plain relative file or folder. The rules are hard-coded, so each case has
/// the same result on Windows and Linux (T-02-22).
/// </summary>
public sealed class ArchiveEntryPathTests
{
    public static TheoryData<string, ErrorCode> Rejected => new()
    {
        { "/x", ErrorCode.ArchiveEntryRooted },
        { @"\x", ErrorCode.ArchiveEntryRooted },
        { "C:x", ErrorCode.ArchiveEntryRooted },
        { "C:/x", ErrorCode.ArchiveEntryRooted },
        { @"C:\x", ErrorCode.ArchiveEntryRooted },
        { @"\\server\share\x", ErrorCode.ArchiveEntryRooted },
        { "a:b", ErrorCode.ArchiveEntryRooted },
        { "..", ErrorCode.ArchiveEntryTraversal },
        { "../x", ErrorCode.ArchiveEntryTraversal },
        { "a/../b", ErrorCode.ArchiveEntryTraversal },
        { @"..\x", ErrorCode.ArchiveEntryTraversal },
        { "a/./b", ErrorCode.ArchiveEntryTraversal },
        { ".", ErrorCode.ArchiveEntryTraversal },
        { "a//b", ErrorCode.ArchiveEntryEmptySegment },
        { "dir//", ErrorCode.ArchiveEntryEmptySegment },
        { "x:y/z", ErrorCode.ArchiveEntryRooted },
        { "ab:c", ErrorCode.ArchiveEntryInvalidCharacter },
        { "dir/a:b", ErrorCode.ArchiveEntryInvalidCharacter },
        { "file.txt:stream", ErrorCode.ArchiveEntryInvalidCharacter },
        { "a<b", ErrorCode.ArchiveEntryInvalidCharacter },
        { "a>b", ErrorCode.ArchiveEntryInvalidCharacter },
        { "a|b", ErrorCode.ArchiveEntryInvalidCharacter },
        { "a?b", ErrorCode.ArchiveEntryInvalidCharacter },
        { "a*b", ErrorCode.ArchiveEntryInvalidCharacter },
        { "a\"b", ErrorCode.ArchiveEntryInvalidCharacter },
        { "a\u0001b", ErrorCode.ArchiveEntryInvalidCharacter },
        { "a\u001Fb", ErrorCode.ArchiveEntryInvalidCharacter },
        { "CON", ErrorCode.ArchiveEntryReservedName },
        { "con.txt", ErrorCode.ArchiveEntryReservedName },
        { "dir/nul", ErrorCode.ArchiveEntryReservedName },
        { "COM0", ErrorCode.ArchiveEntryReservedName },
        { "lpt9.log", ErrorCode.ArchiveEntryReservedName },
        { "COM\u00B9", ErrorCode.ArchiveEntryReservedName },
        { "LPT\u00B3.txt", ErrorCode.ArchiveEntryReservedName },
        { "CONIN$", ErrorCode.ArchiveEntryReservedName },
        { "conout$", ErrorCode.ArchiveEntryReservedName },
        { "AUX .txt", ErrorCode.ArchiveEntryReservedName },
        { "a.", ErrorCode.ArchiveEntryTrailingDotOrSpace },
        { "a ", ErrorCode.ArchiveEntryTrailingDotOrSpace },
        { "dir./x", ErrorCode.ArchiveEntryTrailingDotOrSpace },
        { "...", ErrorCode.ArchiveEntryTrailingDotOrSpace },
    };

    public static TheoryData<string> Accepted =>
    [
        "slot1.sav", "profile/settings.cfg", @"profile\settings.cfg", "a.b.c", "console", "com10", "nullable",
        "\u00E9.sav", "a b/c d.txt", ".hidden", "dir/", "a/b/", @"a\b\",
    ];

    [Theory]
    [MemberData(nameof(Rejected))]
    public void An_unsafe_name_fails_with_its_own_code(string entryName, ErrorCode expected)
    {
        Result<ArchiveEntryPath> result = ArchiveEntryPath.Validate(entryName);

        Assert.False(result.IsSuccess);
        Assert.Equal(expected, result.Error!.Code);
    }

    [Theory]
    [MemberData(nameof(Accepted))]
    public void A_plain_relative_name_passes(string entryName)
    {
        Result<ArchiveEntryPath> result = ArchiveEntryPath.Validate(entryName);

        Assert.True(result.IsSuccess, result.Error?.Code.ToString());
        Assert.Equal(entryName, result.Value!.Value);
    }

    [Fact]
    public void Null_and_empty_names_fail_as_empty()
    {
        Assert.Equal(ErrorCode.ArchiveEntryEmpty, ArchiveEntryPath.Validate(null).Error!.Code);
        Assert.Equal(ErrorCode.ArchiveEntryEmpty, ArchiveEntryPath.Validate(string.Empty).Error!.Code);
        Assert.Empty(ArchiveEntryPath.Validate(string.Empty).Error!.Arguments);
    }

    // Not a theory row: xUnit would round-trip a lone surrogate through its serializer and replace it.
    [Fact]
    public void An_unpaired_surrogate_is_an_invalid_character()
    {
        Assert.Equal(ErrorCode.ArchiveEntryInvalidCharacter, ArchiveEntryPath.Validate("a\uD800b").Error!.Code);
        Assert.Equal(ErrorCode.ArchiveEntryInvalidCharacter, ArchiveEntryPath.Validate("a\uDC00").Error!.Code);
        Assert.Equal(ErrorCode.ArchiveEntryInvalidCharacter, ArchiveEntryPath.Validate("a\uD800").Error!.Code);
        Assert.True(ArchiveEntryPath.Validate("a\U0001F3AE.sav").IsSuccess, "A valid surrogate pair is fine.");
    }

    [Fact]
    public void A_single_valid_segment_passes_as_a_file()
    {
        ArchiveEntryPath path = ArchiveEntryPath.Validate("slot1.sav").Value!;

        Assert.Equal(["slot1.sav"], path.Segments);
        Assert.False(path.IsDirectory);
    }

    [Fact]
    public void One_trailing_separator_marks_a_directory_and_is_not_an_empty_segment()
    {
        ArchiveEntryPath dir = ArchiveEntryPath.Validate("dir/").Value!;
        ArchiveEntryPath nested = ArchiveEntryPath.Validate(@"a\b/").Value!;

        Assert.True(dir.IsDirectory);
        Assert.Equal(["dir"], dir.Segments);
        Assert.True(nested.IsDirectory);
        Assert.Equal(["a", "b"], nested.Segments);
    }

    [Fact]
    public void Both_separators_split_segments()
    {
        Assert.Equal(["a", "b", "c"], ArchiveEntryPath.Validate(@"a/b\c").Value!.Segments);
    }

    [Fact]
    public void The_error_carries_the_entry_name_and_for_two_argument_codes_the_segment()
    {
        OperationError reserved = ArchiveEntryPath.Validate("saves/nul.txt").Error!;
        OperationError trailing = ArchiveEntryPath.Validate("saves/a.").Error!;
        OperationError traversal = ArchiveEntryPath.Validate("../x").Error!;

        Assert.Equal(["saves/nul.txt", "nul.txt"], reserved.Arguments);
        Assert.Equal(["saves/a.", "a."], trailing.Arguments);
        Assert.Equal(["../x"], traversal.Arguments);
    }

    [Fact]
    public void The_first_failing_rule_wins_in_the_documented_order()
    {
        // rooted before anything per segment
        Assert.Equal(ErrorCode.ArchiveEntryRooted, ArchiveEntryPath.Validate("/../con").Error!.Code);
        // empty segment before traversal
        Assert.Equal(ErrorCode.ArchiveEntryEmptySegment, ArchiveEntryPath.Validate("a//..").Error!.Code);
        // traversal before invalid character
        Assert.Equal(ErrorCode.ArchiveEntryTraversal, ArchiveEntryPath.Validate("../a:b").Error!.Code);
        // invalid character before reserved name
        Assert.Equal(ErrorCode.ArchiveEntryInvalidCharacter, ArchiveEntryPath.Validate("con?").Error!.Code);
        // reserved name before trailing dot or space
        Assert.Equal(ErrorCode.ArchiveEntryReservedName, ArchiveEntryPath.Validate("con.").Error!.Code);
        // left to right across segments
        Assert.Equal(ErrorCode.ArchiveEntryTrailingDotOrSpace, ArchiveEntryPath.Validate("a./con").Error!.Code);
    }

    // KNOW-07 entry-names corpus (the hostile-names fixture): each name is refused, none passes.
    [Theory]
    [InlineData("CON", ErrorCode.ArchiveEntryReservedName)]
    [InlineData("a.", ErrorCode.ArchiveEntryTrailingDotOrSpace)]
    [InlineData("a ", ErrorCode.ArchiveEntryTrailingDotOrSpace)]
    [InlineData("C:x", ErrorCode.ArchiveEntryRooted)]
    [InlineData(@"..\x", ErrorCode.ArchiveEntryTraversal)]
    [InlineData("a:b", ErrorCode.ArchiveEntryRooted)]
    public void The_hostile_entry_names_corpus_is_refused(string entryName, ErrorCode expected)
    {
        Assert.Equal(expected, ArchiveEntryPath.Validate(entryName).Error!.Code);
    }

    // The one spelling an entry has inside a ZIP (APPNOTE 4.4.17) and in the manifest: '/' between segments.
    [Theory]
    [InlineData("a.txt", "a.txt")]
    [InlineData("dir\\b.bin", "dir/b.bin")]
    [InlineData("dir/b.bin", "dir/b.bin")]
    [InlineData("dir\\sub\\", "dir/sub/")]
    public void ZipName_joins_segments_with_forward_slashes(string entryName, string expected)
    {
        Assert.Equal(expected, ArchiveEntryPath.Validate(entryName).Value!.ZipName);
    }
}
