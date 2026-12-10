using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace SavegameBunker.Core.Tests.Guards;

/// <summary>
/// Generates documentation-comment IDs by reflection, the form BannedApiAnalyzers reads
/// (<c>M:System.IO.File.Delete(System.String)</c>). The ban lists are never typed by hand: an ID
/// without its parameter list matches no overload that has parameters, and an ID that resolves to
/// nothing is ignored without a diagnostic, so a typo would silently drop a rule (RESEARCH
/// Pitfall 3). The generator was validated against Roslyn's <c>DocumentationCommentId</c> for 399
/// IDs of these same types.
/// </summary>
internal static class DocIdUniverse
{
    private const BindingFlags Declared =
        BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    /// <summary>
    /// The default-deny types: every public member of these is either banned or reviewed as
    /// read-only (plan 02-04 asserts that no member is in neither list).
    /// </summary>
    public static IReadOnlyList<Type> Types { get; } =
    [
        typeof(File),
        typeof(Directory),
        typeof(FileInfo),
        typeof(DirectoryInfo),
        typeof(FileSystemInfo),
        typeof(FileStream),
        typeof(StreamWriter),
        typeof(Path),
        typeof(ZipFile),
        typeof(ZipFileExtensions),
        typeof(ZipArchive),
        typeof(ZipArchiveEntry),
    ];

    /// <summary>The union of <see cref="IdsOf"/> over <see cref="Types"/>, sorted and distinct.</summary>
    public static IReadOnlyList<string> Universe() =>
        [.. Types.SelectMany(IdsOf).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>
    /// The IDs of every public constructor, method and property declared on <paramref name="type"/>.
    /// Property accessors are not listed: the analyzer silently ignores a <c>set_</c> accessor ID, so a
    /// setter is banned through the <c>P:</c> ID, which bans the getter too.
    /// </summary>
    public static IEnumerable<string> IdsOf(Type type)
    {
        string owner = TypeName(type);

        foreach (ConstructorInfo constructor in type.GetConstructors(BindingFlags.Public | BindingFlags.Instance))
            yield return "M:" + owner + ".#ctor" + ParameterList(constructor.GetParameters());

        foreach (MethodInfo method in type.GetMethods(Declared).Where(method => !method.IsSpecialName))
        {
            string generic = method.IsGenericMethodDefinition
                ? "``" + method.GetGenericArguments().Length.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : string.Empty;
            yield return "M:" + owner + "." + method.Name + generic + ParameterList(method.GetParameters());
        }

        foreach (PropertyInfo property in type.GetProperties(Declared))
            yield return "P:" + owner + "." + property.Name + ParameterList(property.GetIndexParameters());
    }

    /// <summary>The <c>T:</c> ID of a type, for type-level bans.</summary>
    public static string TypeId(Type type) => "T:" + TypeName(type);

    private static string ParameterList(ParameterInfo[] parameters) =>
        parameters.Length == 0 ? string.Empty : "(" + string.Join(",", parameters.Select(p => TypeRef(p.ParameterType))) + ")";

    private static string TypeName(Type type)
    {
        // A generic type definition keeps its backtick arity (Task`1), which is what the ID wants.
        return type.FullName!.Replace('+', '.');
    }

    private static string TypeRef(Type type)
    {
        if (type.IsByRef)
            return TypeRef(type.GetElementType()!) + "@";
        if (type.IsPointer)
            return TypeRef(type.GetElementType()!) + "*";
        if (type.IsArray)
        {
            int rank = type.GetArrayRank();
            string dimensions = rank == 1 ? "[]" : "[" + string.Join(",", Enumerable.Repeat("0:", rank)) + "]";
            return TypeRef(type.GetElementType()!) + dimensions;
        }

        if (type.IsGenericParameter)
        {
            string position = type.GenericParameterPosition.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return (type.DeclaringMethod is not null ? "``" : "`") + position;
        }

        if (type.IsGenericType && !type.IsGenericTypeDefinition)
        {
            string definition = type.GetGenericTypeDefinition().FullName!;
            int arity = definition.IndexOf('`', StringComparison.Ordinal);
            StringBuilder name = new(definition[..arity].Replace('+', '.'));
            name.Append('{').AppendJoin(',', type.GetGenericArguments().Select(TypeRef)).Append('}');
            return name.ToString();
        }

        return TypeName(type);
    }
}
