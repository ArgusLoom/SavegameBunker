namespace SavegameBunker.Acceptance.V1;

/// <summary>
/// Pins the known-message matching engine (KNOW-05): a v1 message either maps to exactly one code
/// or the driver fails the test, so a changed v1 message can never be silently misread as success.
/// </summary>
public sealed class V1MessageMapTests
{
    private enum Code
    {
        First,
        Second,
    }

    private static readonly IReadOnlyList<MessageRule<Code>> Rules =
    [
        new(Code.First, Exact: "Backup folder is not available.", Pattern: null, Source: "tests#L1@v1.0.2"),
        new(Code.Second, Exact: null, Pattern: @"unresolved variable %\w+% in "".*""", Source: "tests#L2@v1.0.2"),
    ];

    [Fact]
    public void An_exact_message_maps_to_its_code()
    {
        Assert.Equal(Code.First, V1MessageMap.Map(Rules, "Backup folder is not available."));
    }

    [Fact]
    public void A_message_matching_a_pattern_maps_to_its_code()
    {
        Assert.Equal(Code.Second, V1MessageMap.Map(Rules, "unresolved variable %FOO% in \"%FOO%/x\""));
    }

    [Fact]
    public void A_null_message_is_unmapped()
    {
        Assert.Throws<UnmappedV1MessageException>(() => V1MessageMap.Map(Rules, null));
    }

    [Fact]
    public void An_empty_message_is_unmapped()
    {
        Assert.Throws<UnmappedV1MessageException>(() => V1MessageMap.Map(Rules, ""));
    }

    [Fact]
    public void An_unknown_message_is_unmapped_and_carries_the_text()
    {
        var ex = Assert.Throws<UnmappedV1MessageException>(() => V1MessageMap.Map(Rules, "Something new."));

        Assert.Equal("Something new.", ex.V1Message);
    }

    [Fact]
    public void A_case_variant_of_an_exact_message_is_unmapped()
    {
        Assert.Throws<UnmappedV1MessageException>(() => V1MessageMap.Map(Rules, "backup folder is not available."));
    }

    [Fact]
    public void A_case_variant_of_a_pattern_message_is_unmapped()
    {
        Assert.Throws<UnmappedV1MessageException>(() => V1MessageMap.Map(Rules, "Unresolved variable %FOO% in \"x\""));
    }

    [Fact]
    public void A_pattern_must_match_the_whole_message()
    {
        Assert.Throws<UnmappedV1MessageException>(() => V1MessageMap.Map(Rules, "prefix unresolved variable %FOO% in \"x\" suffix"));
    }

    [Fact]
    public void A_message_matched_by_two_rules_is_unmapped()
    {
        IReadOnlyList<MessageRule<Code>> overlapping =
        [
            new(Code.First, Exact: "Same text.", Pattern: null, Source: "tests#L1@v1.0.2"),
            new(Code.Second, Exact: null, Pattern: @"Same \w+\.", Source: "tests#L2@v1.0.2"),
        ];

        var ex = Assert.Throws<UnmappedV1MessageException>(() => V1MessageMap.Map(overlapping, "Same text."));

        Assert.Equal(2, ex.MatchCount);
    }
}
