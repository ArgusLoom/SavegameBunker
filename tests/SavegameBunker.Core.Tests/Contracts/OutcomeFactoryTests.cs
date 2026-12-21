using System.Reflection;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.Core.Tests.Contracts;

/// <summary>
/// CONT-10 / T-02-32: every outcome case is built only by a Core factory, every union's
/// <c>Match</c> has one function per case, and the restore facade has no member that deletes an
/// archive (OD13).
/// </summary>
public sealed class OutcomeFactoryTests
{
    private const BindingFlags AllInstanceConstructors = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private static readonly Assembly Core = typeof(GameOutcome).Assembly;

    private static bool IsVisibleToDerivedOrPublic(ConstructorInfo constructor) =>
        constructor.IsPublic || constructor.IsFamily || constructor.IsFamilyOrAssembly;

    /// <summary>The concrete types deriving from <paramref name="root"/>, anywhere in Core (internal ones included).</summary>
    private static List<Type> ConcreteCases(Type root, Assembly assembly) =>
        [.. assembly.GetTypes().Where(type => type.IsClass && !type.IsAbstract && root.IsAssignableFrom(type))];

    /// <summary>The abstract unions: types that derive from <paramref name="root"/> and declare a generic Match.</summary>
    private static List<Type> Unions(Type root, Assembly assembly) =>
        [.. assembly.GetTypes().Where(type => type.IsAbstract && type != root && root.IsAssignableFrom(type)
            && type.GetMethod("Match", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly) is not null)];

    internal static IReadOnlyList<string> FindConstructionProblems(Type root, Assembly assembly)
    {
        List<string> problems = [];

        foreach (ConstructorInfo constructor in root.GetConstructors(AllInstanceConstructors).Where(IsVisibleToDerivedOrPublic))
            problems.Add($"{root.FullName}: constructor is {(constructor.IsPublic ? "public" : "protected")}");

        foreach (Type type in assembly.GetTypes().Where(type => type.IsClass && root.IsAssignableFrom(type) && type != root))
        {
            foreach (ConstructorInfo constructor in type.GetConstructors(AllInstanceConstructors).Where(IsVisibleToDerivedOrPublic))
                problems.Add($"{type.FullName}: constructor is {(constructor.IsPublic ? "public" : "protected")}");

            if (!type.IsAbstract && !type.IsSealed)
                problems.Add($"{type.FullName}: concrete case is not sealed");
        }

        return problems;
    }

    /// <summary>
    /// A union's Match must take exactly one <c>Func&lt;Case, T&gt;</c> per concrete case, so a new case
    /// is a compile error at every call site.
    /// </summary>
    internal static IReadOnlyList<string> FindMatchProblems(Type union, IReadOnlyCollection<Type> cases)
    {
        List<string> problems = [];
        MethodInfo? match = union.GetMethod("Match", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        if (match is null)
            return [$"{union.FullName}: no Match method"];

        List<Type> parameterCases = [];
        foreach (ParameterInfo parameter in match.GetParameters())
        {
            Type parameterType = parameter.ParameterType;
            if (!parameterType.IsGenericType || parameterType.GetGenericTypeDefinition() != typeof(Func<,>))
            {
                problems.Add($"{union.FullName}.Match: parameter '{parameter.Name}' is not a Func<case, T>");
                continue;
            }

            parameterCases.Add(parameterType.GetGenericArguments()[0]);
        }

        foreach (Type missing in cases.Except(parameterCases))
            problems.Add($"{union.FullName}.Match: no function for case {missing.Name}");
        foreach (Type unknown in parameterCases.Except(cases))
            problems.Add($"{union.FullName}.Match: function for {unknown.Name}, which is not a case of the union");
        if (parameterCases.Count != parameterCases.Distinct().Count())
            problems.Add($"{union.FullName}.Match: two functions for the same case");

        return problems;
    }

    [Fact]
    public void No_outcome_case_or_base_has_a_public_or_protected_constructor_and_every_case_is_sealed()
    {
        IReadOnlyList<string> problems = FindConstructionProblems(typeof(GameOutcome), Core);

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void The_scan_sees_both_unions_and_all_their_cases()
    {
        List<Type> unions = Unions(typeof(GameOutcome), Core);

        Assert.Contains(typeof(SavegameBunker.Core.Backup.EnsureBackupResult), unions);
        Assert.Contains(typeof(RestoreOutcome), unions);
        Assert.Equal(6, ConcreteCases(typeof(SavegameBunker.Core.Backup.EnsureBackupResult), Core).Count);
        Assert.Equal(5, ConcreteCases(typeof(RestoreOutcome), Core).Count);
    }

    [Fact]
    public void Recovery_is_a_four_case_union_and_Match_names_each_case()
    {
        Assert.Contains(typeof(RecoveryOutcome), Unions(typeof(GameOutcome), Core));
        List<Type> cases = ConcreteCases(typeof(RecoveryOutcome), Core);
        Assert.Equal(4, cases.Count);
        Assert.Empty(FindMatchProblems(typeof(RecoveryOutcome), cases));

        RecoveryOutcome completed = RecoveryOutcome.Completed("left");
        RecoveryOutcome changed = RecoveryOutcome.StateChanged();
        RecoveryOutcome failed = RecoveryOutcome.Failed(OperationError.Of(ErrorCode.VerificationFailed, "archive.zip"));
        RecoveryOutcome cancelled = RecoveryOutcome.Cancelled();

        Assert.Equal(1, completed.Match(_ => 1, _ => 2, _ => 3, _ => 4));
        Assert.Equal("left", Assert.IsType<RecoveryCompleted>(completed).LeftoverPath);
        Assert.Equal(2, changed.Match(_ => 1, _ => 2, _ => 3, _ => 4));
        Assert.Equal(ErrorCode.VerificationFailed, Assert.IsType<RecoveryFailed>(failed).Error.Code);
        Assert.Equal(4, cancelled.Match(_ => 1, _ => 2, _ => 3, _ => 4));
    }

    [Fact]
    public void StatusChecked_is_built_only_by_its_factory_and_refuses_a_null_report()
    {
        // The carrier of a sweep result (PA-12): sealed, no public constructor, and not a union with a Match.
        Assert.True(typeof(StatusChecked).IsSealed);
        Assert.DoesNotContain(typeof(StatusChecked).GetConstructors(AllInstanceConstructors), IsVisibleToDerivedOrPublic);
        Assert.DoesNotContain(typeof(StatusChecked), Unions(typeof(GameOutcome), Core));
        Assert.Throws<ArgumentNullException>(() => StatusChecked.Of(null!));
    }

    [Fact]
    public void Each_Match_has_one_function_per_concrete_case_of_its_union()
    {
        List<string> problems = [];
        foreach (Type union in Unions(typeof(GameOutcome), Core))
            problems.AddRange(FindMatchProblems(union, ConcreteCases(union, Core)));

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void The_scans_find_a_public_constructor_an_unsealed_case_and_a_missing_match_function()
    {
        // The samples are only metadata for the scans; constructing them keeps CA1812 satisfied.
        GC.KeepAlive(new SampleUnion[] { new SampleCaseA(), new SampleCaseB(), new SampleCaseC() });
        Assembly sample = typeof(SampleUnion).Assembly;

        IReadOnlyList<string> construction = FindConstructionProblems(typeof(SampleBase), sample);
        IReadOnlyList<string> match = FindMatchProblems(typeof(SampleUnion), [typeof(SampleCaseA), typeof(SampleCaseB)]);

        Assert.Contains(construction, problem => problem.Contains("SampleCaseA: constructor is public", StringComparison.Ordinal));
        Assert.Contains(construction, problem => problem.Contains("SampleCaseB: concrete case is not sealed", StringComparison.Ordinal));
        Assert.Contains(match, problem => problem.Contains("no function for case SampleCaseB", StringComparison.Ordinal));
    }

    [Fact]
    public void The_restore_facade_has_no_member_that_deletes_an_archive()
    {
        string[] names = [.. typeof(IRestoreEngine).GetMembers().Select(member => member.Name)];

        Assert.Single(names);
        Assert.DoesNotContain(names, name => name.Contains("Delete", StringComparison.OrdinalIgnoreCase));
    }

    // Sample shapes the scans must flag; abstract or never instantiated, so they only supply metadata.
    internal abstract class SampleBase
    {
        private protected SampleBase()
        {
        }
    }

    internal abstract class SampleUnion : SampleBase
    {
        public abstract T Match<T>(Func<SampleCaseA, T> a);
    }

    internal sealed class SampleCaseA : SampleUnion
    {
        public SampleCaseA()
        {
        }

        public override T Match<T>(Func<SampleCaseA, T> a) => a(this);
    }

    internal class SampleCaseB : SampleUnion
    {
        internal SampleCaseB()
        {
        }

        public override T Match<T>(Func<SampleCaseA, T> a) => throw new NotSupportedException();
    }

    // A subtype keeps SampleCaseB unsealed for CA1852 while the scan still reports it.
    internal sealed class SampleCaseC : SampleCaseB
    {
    }
}
