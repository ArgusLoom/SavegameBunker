using System.Reflection;
using SavegameBunker.Acceptance.Contracts;

namespace SavegameBunker.Acceptance.V1;

/// <summary>
/// Guards against a contract that runs nowhere: every public abstract contract needs exactly one
/// <c>&lt;Contract&gt;_V1</c> subclass in this assembly and at least one test, or the skip gate
/// would count zero results for it and still look green (T-01-05).
/// </summary>
public sealed class ContractCompletenessTests
{
    /// <summary>
    /// Returns one sentence per defect: a contract with no concrete subclass among
    /// <paramref name="candidates"/>, with more than one, with one that is not named
    /// <c>&lt;Contract&gt;_V1</c>, with one that is not publicly visible (xUnit discovers only public classes),
    /// or with no public <c>Fact</c>/<c>Theory</c> method.
    /// </summary>
    internal static IReadOnlyList<string> FindProblems(IEnumerable<Type> contracts, IEnumerable<Type> candidates)
    {
        var concrete = candidates.Where(t => t is { IsClass: true, IsAbstract: false }).ToList();
        var problems = new List<string>();

        foreach (var contract in contracts)
        {
            var subclasses = concrete.Where(t => t.IsSubclassOf(contract)).ToList();
            if (subclasses.Count == 0)
            {
                problems.Add($"{contract.Name} has no _V1 subclass.");
            }
            else if (subclasses.Count > 1)
            {
                problems.Add($"{contract.Name} has more than one concrete subclass: {string.Join(", ", subclasses.Select(t => t.Name))}.");
            }
            else if (subclasses[0].Name != contract.Name + "_V1")
            {
                problems.Add($"{contract.Name}'s only subclass is named {subclasses[0].Name}, not {contract.Name}_V1.");
            }
            else if (!subclasses[0].IsVisible)
            {
                problems.Add($"{contract.Name}'s subclass {subclasses[0].Name} is not public, so xUnit never discovers it.");
            }

            var hasTest = contract
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Any(m => m.IsDefined(typeof(FactAttribute), inherit: true) || m.IsDefined(typeof(TheoryAttribute), inherit: true));
            if (!hasTest)
            {
                problems.Add($"{contract.Name} declares no test method.");
            }
        }

        return problems;
    }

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
        // A real pair: a visible subclass of a sample would itself be discovered and run by xUnit.
        var problems = FindProblems([typeof(ScanContract)], [typeof(ScanContract), typeof(ScanContract_V1)]);

        Assert.Empty(problems);
    }

    [Fact]
    public void A_contract_whose_only_subclass_is_not_public_is_reported()
    {
        var problems = FindProblems([typeof(SampleHidden)], [typeof(SampleHidden), typeof(SampleHidden_V1)]);

        Assert.Contains(problems, p => p.Contains(nameof(SampleHidden)) && p.Contains("not public"));
    }

    private static List<Type> ContractsOf(Assembly assembly) =>
        assembly.GetExportedTypes()
            .Where(t => t.IsAbstract && !t.IsSealed && t.IsSubclassOf(typeof(AcceptanceContract)))
            .ToList();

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
