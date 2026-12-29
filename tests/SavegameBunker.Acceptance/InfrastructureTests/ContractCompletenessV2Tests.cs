using SavegameBunker.Acceptance.Contracts;
using SavegameBunker.Acceptance.Infrastructure;
using SavegameBunker.Acceptance.V2;

namespace SavegameBunker.Acceptance.InfrastructureTests;

/// <summary>
/// Guards against a contract that never runs against v2: every public abstract contract needs
/// exactly one <c>&lt;Contract&gt;_V2</c> subclass in this assembly (CONT-12). The rule itself is
/// <see cref="ContractCompleteness.FindProblems"/>, self-tested here with sample classes.
/// </summary>
public sealed class ContractCompletenessV2Tests
{
    [Fact]
    public void Every_real_contract_has_exactly_one_v2_subclass_and_a_test()
    {
        var assembly = typeof(AcceptanceContract).Assembly;

        var problems = ContractCompleteness.FindProblems(
            ContractCompleteness.ContractsOf(assembly), assembly.GetTypes(), "_V2");

        Assert.Empty(problems);
    }

    [Fact]
    public void The_acceptance_assembly_holds_at_least_one_contract()
    {
        Assert.NotEmpty(ContractCompleteness.ContractsOf(typeof(AcceptanceContract).Assembly));
    }

    [Fact]
    public void A_contract_without_a_v2_subclass_is_reported()
    {
        var problems = ContractCompleteness.FindProblems([typeof(SampleLonely)], [typeof(SampleLonely)], "_V2");

        Assert.Contains(problems, p => p.Contains(nameof(SampleLonely), StringComparison.Ordinal) && p.Contains("no _V2 subclass", StringComparison.Ordinal));
    }

    [Fact]
    public void A_contract_with_two_subclasses_is_reported()
    {
        var problems = ContractCompleteness.FindProblems([typeof(SampleTwice)], [typeof(SampleTwice), typeof(SampleTwice_V2), typeof(SampleTwice_V2Again)], "_V2");

        Assert.Contains(problems, p => p.Contains(nameof(SampleTwice), StringComparison.Ordinal) && p.Contains("more than one", StringComparison.Ordinal));
    }

    [Fact]
    public void A_contract_without_a_test_method_is_reported()
    {
        var problems = ContractCompleteness.FindProblems([typeof(SampleEmpty)], [typeof(SampleEmpty), typeof(SampleEmpty_V2)], "_V2");

        Assert.Contains(problems, p => p.Contains(nameof(SampleEmpty), StringComparison.Ordinal) && p.Contains("no test method", StringComparison.Ordinal));
    }

    [Fact]
    public void A_complete_contract_has_no_problems()
    {
        // A real pair: a visible subclass of a sample would itself be discovered and run by xUnit.
        var problems = ContractCompleteness.FindProblems([typeof(ScanContract)], [typeof(ScanContract), typeof(ScanContract_V2)], "_V2");

        Assert.Empty(problems);
    }

    [Fact]
    public void A_contract_whose_only_subclass_is_not_public_is_reported()
    {
        var problems = ContractCompleteness.FindProblems([typeof(SampleHidden)], [typeof(SampleHidden), typeof(SampleHidden_V2)], "_V2");

        Assert.Contains(problems, p => p.Contains(nameof(SampleHidden), StringComparison.Ordinal) && p.Contains("not public", StringComparison.Ordinal));
    }

    // xUnit never runs the samples: the public ones are abstract (abstract classes are not
    // discovered) and their _V2 subclasses are internal (xUnit discovers public classes only).
    public abstract class SampleLonely
    {
        [Fact]
        public void T() { }
    }

    public abstract class SampleTwice
    {
        [Fact]
        public void T() { }
    }

    internal sealed class SampleTwice_V2 : SampleTwice;

    internal sealed class SampleTwice_V2Again : SampleTwice;

    internal abstract class SampleEmpty;

    internal sealed class SampleEmpty_V2 : SampleEmpty;

    public abstract class SampleHidden
    {
        [Fact]
        public void T() { }
    }

    internal sealed class SampleHidden_V2 : SampleHidden;
}
