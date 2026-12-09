using SavegameBunker.Acceptance.Infrastructure;

namespace SavegameBunker.Acceptance.InfrastructureTests;

/// <summary>
/// Pins the decision skip reason, because the skip gate matches it textually: one test changed by
/// two decisions must always read the same, whatever order the traits arrive in.
/// </summary>
public sealed class DecisionSkipReasonTests
{
    [Fact]
    public void Two_ids_come_out_sorted_whatever_the_input_order()
    {
        Assert.Equal("decision:OD13,OD15", DecisionSkipReason.For(["OD15", "OD13"]));
    }

    [Fact]
    public void Two_ids_already_sorted_stay_sorted()
    {
        Assert.Equal("decision:OD13,OD15", DecisionSkipReason.For(["OD13", "OD15"]));
    }

    [Fact]
    public void A_single_id_gets_the_prefix_only()
    {
        Assert.Equal("decision:OD8", DecisionSkipReason.For(["OD8"]));
    }

    [Fact]
    public void A_repeated_id_is_listed_once()
    {
        Assert.Equal("decision:OD13", DecisionSkipReason.For(["OD13", "OD13"]));
    }

    [Fact]
    public void Ids_sort_by_number_not_by_text()
    {
        Assert.Equal("decision:OD8,OD13", DecisionSkipReason.For(["OD13", "OD8"]));
    }

    [Fact]
    public void No_ids_is_an_error_because_a_skip_needs_a_reason()
    {
        Assert.Throws<ArgumentException>(() => DecisionSkipReason.For([]));
    }
}
