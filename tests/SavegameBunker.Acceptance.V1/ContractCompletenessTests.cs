using SavegameBunker.Acceptance.Contracts;
using SavegameBunker.Acceptance.Infrastructure;

namespace SavegameBunker.Acceptance.V1;

/// <summary>
/// Guards against a contract that runs nowhere: every public abstract contract needs exactly one
/// <c>&lt;Contract&gt;_V1</c> subclass in this assembly and at least one test, or the skip gate
/// would count zero results for it and still look green (T-01-05).
/// </summary>
public sealed class ContractCompletenessTests
{
    [Fact]
    public void The_acceptance_assembly_holds_at_least_one_contract()
    {
        Assert.NotEmpty(ContractCompleteness.ContractsOf(typeof(AcceptanceContract).Assembly));
    }

    [Fact]
    public void Every_real_contract_has_exactly_one_v1_subclass_and_a_test()
    {
        var problems = ContractCompleteness.FindProblems(ContractCompleteness.ContractsOf(typeof(AcceptanceContract).Assembly), typeof(V1Driver).Assembly.GetTypes(), "_V1");

        Assert.Empty(problems);
    }

    [Fact]
    public void A_contract_without_a_v1_subclass_is_reported()
    {
        var problems = ContractCompleteness.FindProblems([typeof(SampleLonely)], [typeof(SampleLonely)], "_V1");

        Assert.Contains(problems, p => p.Contains(nameof(SampleLonely), StringComparison.Ordinal) && p.Contains("no _V1 subclass", StringComparison.Ordinal));
    }

    [Fact]
    public void A_contract_with_two_subclasses_is_reported()
    {
        var problems = ContractCompleteness.FindProblems([typeof(SampleTwice)], [typeof(SampleTwice), typeof(SampleTwice_V1), typeof(SampleTwice_V1Again)], "_V1");

        Assert.Contains(problems, p => p.Contains(nameof(SampleTwice), StringComparison.Ordinal) && p.Contains("more than one", StringComparison.Ordinal));
    }

    [Fact]
    public void A_contract_without_a_test_method_is_reported()
    {
        var problems = ContractCompleteness.FindProblems([typeof(SampleEmpty)], [typeof(SampleEmpty), typeof(SampleEmpty_V1)], "_V1");

        Assert.Contains(problems, p => p.Contains(nameof(SampleEmpty), StringComparison.Ordinal) && p.Contains("no test method", StringComparison.Ordinal));
    }

    [Fact]
    public void A_complete_contract_has_no_problems()
    {
        // A real pair: a visible subclass of a sample would itself be discovered and run by xUnit.
        var problems = ContractCompleteness.FindProblems([typeof(ScanContract)], [typeof(ScanContract), typeof(ScanContract_V1)], "_V1");

        Assert.Empty(problems);
    }

    [Fact]
    public void A_contract_whose_only_subclass_is_not_public_is_reported()
    {
        var problems = ContractCompleteness.FindProblems([typeof(SampleHidden)], [typeof(SampleHidden), typeof(SampleHidden_V1)], "_V1");

        Assert.Contains(problems, p => p.Contains(nameof(SampleHidden), StringComparison.Ordinal) && p.Contains("not public", StringComparison.Ordinal));
    }

    // xUnit never runs the samples: the public ones are abstract (abstract classes are not
    // discovered) and their _V1 subclasses are internal (xUnit discovers public classes only).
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

    internal sealed class SampleTwice_V1 : SampleTwice;

    internal sealed class SampleTwice_V1Again : SampleTwice;

    internal abstract class SampleEmpty;

    internal sealed class SampleEmpty_V1 : SampleEmpty;

    public abstract class SampleHidden
    {
        [Fact]
        public void T() { }
    }

    internal sealed class SampleHidden_V1 : SampleHidden;
}
