using System.Reflection;
using SavegameBunker.Acceptance.Contracts;

namespace SavegameBunker.Acceptance.Infrastructure;

/// <summary>
/// The rule behind both completeness guards (<c>_V1</c> in Acceptance.V1, <c>_V2</c> in this
/// project): a contract that no engine runs would give the skip gate zero results for it and still
/// look green (T-01-05). One method with the engine suffix as a parameter keeps the two guards from
/// drifting apart.
/// </summary>
public static class ContractCompleteness
{
    /// <summary>
    /// Returns one sentence per defect: a contract with no concrete subclass among
    /// <paramref name="candidates"/>, with more than one, with one that is not named
    /// <c>&lt;Contract&gt;&lt;suffix&gt;</c>, with one that is not publicly visible (xUnit discovers only
    /// public classes), or with no public <c>Fact</c>/<c>Theory</c> method.
    /// </summary>
    /// <param name="contracts">The abstract contract classes that must each be run.</param>
    /// <param name="candidates">The types to search for the engine subclasses.</param>
    /// <param name="suffix">The engine suffix a subclass must carry, for example <c>_V1</c> or <c>_V2</c>.</param>
    public static IReadOnlyList<string> FindProblems(IEnumerable<Type> contracts, IEnumerable<Type> candidates, string suffix)
    {
        var concrete = candidates.Where(t => t is { IsClass: true, IsAbstract: false }).ToList();
        var problems = new List<string>();

        foreach (var contract in contracts)
        {
            var subclasses = concrete.Where(t => t.IsSubclassOf(contract)).ToList();
            if (subclasses.Count == 0)
            {
                problems.Add($"{contract.Name} has no {suffix} subclass.");
            }
            else if (subclasses.Count > 1)
            {
                problems.Add($"{contract.Name} has more than one concrete subclass: {string.Join(", ", subclasses.Select(t => t.Name))}.");
            }
            else if (subclasses[0].Name != contract.Name + suffix)
            {
                problems.Add($"{contract.Name}'s only subclass is named {subclasses[0].Name}, not {contract.Name}{suffix}.");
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

    /// <summary>The public abstract contract classes of <paramref name="assembly"/>.</summary>
    public static IReadOnlyList<Type> ContractsOf(Assembly assembly) =>
        assembly.GetExportedTypes()
            .Where(t => t.IsAbstract && !t.IsSealed && t.IsSubclassOf(typeof(AcceptanceContract)))
            .ToList();
}
