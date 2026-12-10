namespace SavegameBunker.Core.Tests.Guards;

/// <summary>
/// The comment filter feeding the allowlist guards. In the App folders where RS0030 is off it is the only
/// enforcement, so it may report too much but must never drop code: a line is dropped only when all of it
/// is comment (code review WR-10).
/// </summary>
public sealed class SourceScanTests
{
    private static int[] KeptLines(params string[] lines) =>
        [.. SourceScan.CodeLines(lines).Select(line => line.Line)];

    [Fact]
    public void A_line_comment_and_a_whole_block_comment_are_dropped()
    {
        Assert.Equal([4], KeptLines(
            "// File.Delete(p);",
            "/* File.Delete(p);",
            "   still comment */",
            "int kept = 1;"));
    }

    [Fact]
    public void Code_after_a_block_comment_that_opens_the_line_is_kept()
    {
        Assert.Equal([1], KeptLines("/* c */ File.Delete(p);"));
    }

    [Fact]
    public void Code_after_the_end_of_a_multi_line_block_comment_is_kept()
    {
        Assert.Equal([2], KeptLines(
            "/* starts",
            "   ends */ File.Delete(p);"));
    }

    [Fact]
    public void A_block_comment_that_ends_with_only_a_line_comment_after_it_is_dropped()
    {
        Assert.Equal([3], KeptLines(
            "/* starts",
            "   ends */ // trailing",
            "int kept = 1;"));
    }

    [Fact]
    public void A_block_that_reopens_after_code_keeps_the_code_line_and_drops_the_next()
    {
        Assert.Equal([1, 3], KeptLines(
            "/* a */ File.Delete(p); /* b",
            "   still comment",
            "   */ File.Move(a, b);"));
    }
}
