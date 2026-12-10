using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Tests.Architecture;

namespace SavegameBunker.App.Tests;

/// <summary>
/// CONT-04: Core names its failures with an <see cref="ErrorCode"/> and App owns every word the user
/// reads. These tests make the pairing mechanical: each code has declared parameters, each code has
/// exactly one <c>Error_&lt;Code&gt;</c> text whose format items match them, no text names a code that
/// does not exist, and the checked-in designer exposes exactly the resx keys (the build does not run
/// the resx generator, so it could otherwise drift).
/// </summary>
public sealed partial class ResxCoverageTests
{
    private const string ErrorPrefix = "Error_";

    [GeneratedRegex(@"\{\{|\}\}|\{(?<index>\d+)(?:[,:][^{}]*)?\}")]
    private static partial Regex FormatItem();

    private static Dictionary<string, string> ReadResx()
    {
        string path = Path.Combine(RepoPaths.Src, "SavegameBunker.App", "Properties", "Strings.resx");
        return XDocument.Load(path).Root!
            .Elements("data")
            .ToDictionary(
                data => (string)data.Attribute("name")!,
                data => (string)data.Element("value")!,
                StringComparer.Ordinal);
    }

    private static FieldInfo[] CodeFields() =>
        typeof(ErrorCode).GetFields(BindingFlags.Public | BindingFlags.Static);

    /// <summary>
    /// Problems with <paramref name="text"/> as the message of a code with <paramref name="parameterCount"/>
    /// parameters: its format items (escaped braces ignored) must be exactly <c>{0}</c>..<c>{n-1}</c>.
    /// </summary>
    internal static IReadOnlyList<string> FormatProblems(string text, int parameterCount)
    {
        HashSet<int> used =
        [
            .. FormatItem().Matches(text)
                .Where(match => match.Groups["index"].Success)
                .Select(match => int.Parse(match.Groups["index"].Value, System.Globalization.CultureInfo.InvariantCulture)),
        ];

        List<string> problems = [];
        for (int index = 0; index < parameterCount; index++)
        {
            if (!used.Contains(index))
                problems.Add($"format item {{{index}}} is missing");
        }

        foreach (int index in used.Where(index => index >= parameterCount).Order())
            problems.Add($"format item {{{index}}} has no declared parameter");

        return problems;
    }

    [Fact]
    public void Every_error_code_declares_its_parameters_and_has_a_matching_resx_text()
    {
        Dictionary<string, string> resx = ReadResx();
        List<string> problems = [];

        foreach (FieldInfo field in CodeFields())
        {
            ErrorParametersAttribute? parameters = field.GetCustomAttribute<ErrorParametersAttribute>();
            if (parameters is null)
            {
                problems.Add($"{field.Name}: no ErrorParameters attribute");
                continue;
            }

            if (!resx.TryGetValue(ErrorPrefix + field.Name, out string? text))
            {
                problems.Add($"{field.Name}: no {ErrorPrefix}{field.Name} text in Strings.resx");
                continue;
            }

            problems.AddRange(FormatProblems(text, parameters.Names.Count).Select(problem => $"{field.Name}: {problem}"));
        }

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    }

    [Fact]
    public void Every_error_resx_key_names_an_existing_code()
    {
        HashSet<string> codes = [.. CodeFields().Select(field => field.Name)];

        string[] orphans =
        [
            .. ReadResx().Keys
                .Where(key => key.StartsWith(ErrorPrefix, StringComparison.Ordinal))
                .Where(key => !codes.Contains(key[ErrorPrefix.Length..]))
                .Order(StringComparer.Ordinal),
        ];

        Assert.True(orphans.Length == 0, "Error texts without an ErrorCode: " + string.Join(", ", orphans));
    }

    [Fact]
    public void The_designer_exposes_exactly_the_resx_keys()
    {
        string[] resxKeys = [.. ReadResx().Keys.Order(StringComparer.Ordinal)];
        string[] designerKeys =
        [
            .. typeof(Strings).GetProperties(BindingFlags.Public | BindingFlags.Static)
                .Where(property => property.PropertyType == typeof(string))
                .Select(property => property.Name)
                .Order(StringComparer.Ordinal),
        ];

        Assert.Equal(resxKeys, designerKeys);
    }

    [Fact]
    public void The_code_and_error_text_sets_are_not_empty_so_the_coverage_checks_are_not_vacuous()
    {
        Assert.NotEmpty(CodeFields());
        Assert.Contains(ReadResx().Keys, key => key.StartsWith(ErrorPrefix, StringComparison.Ordinal));
    }

    [Fact]
    public void One_format_item_too_many_for_the_declared_parameters_is_a_problem()
    {
        Assert.NotEmpty(FormatProblems("{0} and {1}", parameterCount: 1));
    }

    [Fact]
    public void One_format_item_too_few_for_the_declared_parameters_is_a_problem()
    {
        Assert.NotEmpty(FormatProblems("only {0}", parameterCount: 2));
    }

    [Fact]
    public void A_text_with_exactly_the_declared_items_has_no_problem_whatever_their_order()
    {
        Assert.Empty(FormatProblems("{1} before {0}", parameterCount: 2));
    }

    [Fact]
    public void A_zero_parameter_text_has_no_format_item_and_escaped_braces_are_not_items()
    {
        Assert.Empty(FormatProblems("The path is empty.", parameterCount: 0));
        Assert.Empty(FormatProblems("Literal {{0}} braces.", parameterCount: 0));
        Assert.NotEmpty(FormatProblems("The path {0} is empty.", parameterCount: 0));
    }
}
