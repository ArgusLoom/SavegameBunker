using System.Reflection;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Tests.Outcomes;

/// <summary>
/// CONT-04 shape rules over Core's public surface: no <c>out</c> parameter (outcomes are returned,
/// not smuggled through a parameter) and no text property (Core never words a message), and the two
/// outcome types are built only through their factories.
/// </summary>
/// <remarks>
/// <c>Deconstruct</c> is exempt from the out-parameter rule: C# deconstruction is defined as a method
/// with <c>out</c> parameters, so every positional record (for example <c>KnownFolderValues</c>)
/// carries one. It returns nothing and reports no outcome, which is what the rule guards against.
/// </remarks>
public sealed class OutcomeShapeTests
{
    private static readonly string[] TextPropertyNames = ["Message", "Text", "Description", "Caption"];

    private const BindingFlags AllDeclared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static bool IsVisibleOutside(MethodBase method) => method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly;

    /// <summary>Violations among the public and protected members of <paramref name="types"/>.</summary>
    internal static IReadOnlyList<string> FindProblems(IEnumerable<Type> types)
    {
        List<string> problems = [];
        foreach (Type type in types)
        {
            IEnumerable<MethodBase> callables = type.GetMethods(AllDeclared).Cast<MethodBase>()
                .Concat(type.GetConstructors(AllDeclared))
                .Where(IsVisibleOutside);

            foreach (MethodBase callable in callables.Where(callable => callable.Name != "Deconstruct"))
            {
                foreach (ParameterInfo parameter in callable.GetParameters().Where(parameter => parameter.IsOut))
                    problems.Add($"{type.FullName}.{callable.Name}: out parameter '{parameter.Name}'");
            }

            foreach (PropertyInfo property in type.GetProperties(AllDeclared))
            {
                MethodInfo? getter = property.GetMethod;
                if (property.PropertyType == typeof(string)
                    && getter is not null
                    && IsVisibleOutside(getter)
                    && TextPropertyNames.Contains(property.Name, StringComparer.Ordinal))
                {
                    problems.Add($"{type.FullName}.{property.Name}: text property");
                }
            }
        }

        return problems;
    }

    [Fact]
    public void Core_exposes_no_out_parameter_and_no_text_property()
    {
        IReadOnlyList<string> problems = FindProblems(typeof(EngineServices).Assembly.GetExportedTypes());

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void The_scan_finds_an_out_parameter_and_a_text_property()
    {
        IReadOnlyList<string> problems = FindProblems([typeof(SampleViolations)]);

        Assert.Contains(problems, problem => problem.Contains("out parameter 'value'", StringComparison.Ordinal));
        Assert.Contains(problems, problem => problem.Contains("SampleViolations.Message", StringComparison.Ordinal));
        Assert.Contains(problems, problem => problem.Contains("SampleViolations..ctor", StringComparison.Ordinal));
    }

    [Fact]
    public void The_scan_ignores_private_members_and_non_text_properties()
    {
        // SampleClean also carries a public Deconstruct with out parameters, which is exempt.
        Assert.Empty(FindProblems([typeof(SampleClean)]));
    }

    [Fact]
    public void Outcome_types_have_no_public_constructor()
    {
        Assert.Empty(typeof(OperationError).GetConstructors());
        Assert.Empty(typeof(Result<>).GetConstructors());
    }

    // Abstract so the samples are never instantiated (CA1812); the scan only reads their metadata.
    internal abstract class SampleViolations
    {
        protected SampleViolations(out int value) => value = 0;

        public static bool TryRead(out string value)
        {
            value = string.Empty;
            return true;
        }

        public abstract string Message { get; }
    }

    internal abstract class SampleClean
    {
        public abstract string Name { get; }

        public static void Deconstruct(out int first, out int second)
        {
            first = 0;
            second = 0;
        }

        private static bool TryRead(out string value)
        {
            value = string.Empty;
            return true;
        }

        private static string Text => TryRead(out string text) ? text : string.Empty;
    }
}
