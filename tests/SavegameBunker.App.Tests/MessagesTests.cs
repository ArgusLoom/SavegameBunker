using SavegameBunker.Core;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.App.Tests;

/// <summary>
/// <see cref="Messages.Describe"/> is the only place an error becomes text (CONT-04): the resx text
/// with the error's arguments as values, never the diagnostic detail.
/// </summary>
public sealed class MessagesTests
{
    private static readonly KnownFolderValues Folders = new(
        Documents: @"C:\Users\test\Documents",
        SavedGames: @"C:\Users\test\Saved Games",
        AppData: @"C:\Users\test\AppData\Roaming",
        LocalAppData: @"C:\Users\test\AppData\Local",
        UserProfile: @"C:\Users\test");

    [Fact]
    public void A_real_core_failure_is_described_with_its_argument()
    {
        Result<string> resolved = EngineServices.Create(Folders).Paths.Resolve("%NOPE%/x", baseDirectory: null);

        Assert.False(resolved.IsSuccess);
        string text = Messages.Describe(resolved.Error!);
        Assert.Contains("%NOPE%", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_zero_parameter_code_has_its_plain_text()
    {
        Assert.Equal("The path is empty.", Messages.Describe(OperationError.Of(ErrorCode.PathEmpty)));
    }

    [Fact]
    public void Braces_in_an_argument_are_shown_literally()
    {
        string text = Messages.Describe(OperationError.Of(ErrorCode.PathNotAbsolute, "a{0}b"));

        Assert.Contains("a{0}b", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_stray_brace_in_an_argument_does_not_throw()
    {
        string text = Messages.Describe(OperationError.Of(ErrorCode.PathUnusable, "}{"));

        Assert.Contains("}{", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Diagnostic_detail_is_never_part_of_the_text()
    {
        OperationError error = OperationError.Of(ErrorCode.PathUnusable, "x").WithDetail("EXCEPTION-TEXT-FOR-THE-LOG");

        Assert.DoesNotContain("EXCEPTION-TEXT-FOR-THE-LOG", Messages.Describe(error), StringComparison.Ordinal);
    }

    [Fact]
    public void Arguments_fill_the_format_items_in_declaration_order()
    {
        Assert.Equal("first|second", Messages.Format("{0}|{1}", ["first", "second"]));
    }

    [Fact]
    public void A_code_without_a_resx_text_throws_naming_the_code()
    {
        InvalidOperationException thrown = Assert.Throws<InvalidOperationException>(
            () => Messages.Describe(OperationError.Of((ErrorCode)9999)));

        Assert.Contains("9999", thrown.Message, StringComparison.Ordinal);
    }
}
