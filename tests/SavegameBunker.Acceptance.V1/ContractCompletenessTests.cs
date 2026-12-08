using System.Reflection;
using SavegameBunker.Acceptance.Contracts;

namespace SavegameBunker.Acceptance.V1;

/// <summary>
/// Guards against a contract that runs nowhere: every public abstract contract needs exactly one
/// <c>&lt;Contract&gt;_V1</c> subclass in this assembly and at least one test, or the skip gate
/// would count zero results for it and still look green (RED stub).
/// </summary>
public sealed class ContractCompletenessTests
{
    internal static IReadOnlyList<string> FindProblems(IEnumerable<Type> contracts, IEnumerable<Type> candidates) => [];

    [Fact]
    public void The_acceptance_assembly_holds_at_least_one_contract()
    {
        Assert.NotEmpty(ContractsOf(typeof(AcceptanceContract).Assembly));
    }

    [Fact]
    public void Every_real_contract_has_exactly_one_v1_subclass_and_a_test()
    {
        var problems = FindProblems(ContractsOf(typeof(AcceptanceContract).Assembly), typeof(V1Driver).Assembly.GetTypes());

        Assert.Empty(problems);
    }

    [Fact]
    public void A_contract_without_a_v1_subclass_is_reported()
    {
        var problems = FindProblems([typeof(SampleLonely)], [typeof(SampleLonely)]);

        Assert.Contains(problems, p => p.Contains(nameof(SampleLonely)) && p.Contains("no _V1 subclass"));
    }

    [Fact]
    public void A_contract_with_two_subclasses_is_reported()
    {
        var problems = FindProblems([typeof(SampleTwice)], [typeof(SampleTwice), typeof(SampleTwice_V1), typeof(SampleTwice_V1Again)]);

        Assert.Contains(problems, p => p.Contains(nameof(SampleTwice)) && p.Contains("more than one"));
    }

    [Fact]
    public void A_contract_without_a_test_method_is_reported()
    {
        var problems = FindProblems([typeof(SampleEmpty)], [typeof(SampleEmpty), typeof(SampleEmpty_V1)]);

        Assert.Contains(problems, p => p.Contains(nameof(SampleEmpty)) && p.Contains("no test method"));
    }

    [Fact]
    public void A_complete_contract_has_no_problems()
    {
        var problems = FindProblems([typeof(SampleFull)], [typeof(SampleFull), typeof(SampleFull_V1)]);

        Assert.Empty(problems);
    }

    private static List<Type> ContractsOf(Assembly assembly) =>
        assembly.GetExportedTypes()
            .Where(t => t.IsAbstract && !t.IsSealed && t.IsSubclassOf(typeof(AcceptanceContract)))
            .ToList();

    // The samples are internal so xUnit never discovers or runs them.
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

    public abstract class SampleFull
    {
        [Theory]
        [InlineData(1)]
        public void T(int _) { }
    }

    internal sealed class SampleFull_V1 : SampleFull;
}
