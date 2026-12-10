using SavegameBunker.Acceptance.Contracts;
using SavegameBunker.Acceptance.Infrastructure;

namespace SavegameBunker.Acceptance.InfrastructureTests;

/// <summary>
/// Guards against a contract that never runs against v2: every public abstract contract needs
/// exactly one <c>&lt;Contract&gt;_V2</c> subclass in this assembly (CONT-12). The rule itself is
/// <see cref="ContractCompleteness.FindProblems"/>, shared with the <c>_V1</c> guard and
/// self-tested there.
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
}
