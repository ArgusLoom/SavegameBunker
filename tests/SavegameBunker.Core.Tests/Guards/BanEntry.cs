using System.Reflection;
using System.Runtime.InteropServices;
using SavegameBunker.Core.Tests.Architecture;

namespace SavegameBunker.Core.Tests.Guards;

/// <summary>
/// One entry of a <c>build/BannedSymbols*.txt</c> or <c>build/ReadOnlyApis.txt</c> list, kept with
/// its file and line so a failing guard names the exact entry. The guards parse the lists as data:
/// the banned-API analyzer ignores an ID that resolves to nothing, so only a test that resolves
/// every entry stops a typo from silently dropping a rule (RESEARCH Pitfall 3).
/// </summary>
/// <param name="File">The list file name, for example <c>BannedSymbols.Mutations.txt</c>.</param>
/// <param name="Line">The 1-based line number of the entry.</param>
/// <param name="Kind">The documentation-ID prefix: <c>M</c>, <c>P</c>, <c>T</c>, <c>N</c>, <c>F</c> or <c>E</c>; <c>?</c> for an entry without one.</param>
/// <param name="Id">The full ID with the <c>;message</c> part removed.</param>
/// <param name="Message">The text after <c>;</c>, or empty.</param>
internal sealed record BanEntry(string File, int Line, char Kind, string Id, string Message)
{
    private static readonly Lazy<IReadOnlyList<Assembly>> Runtime = new(LoadRuntimeAssemblies);

    /// <summary>The <c>build/</c> folder that holds every list.</summary>
    public static string BuildFolder => Path.Combine(RepoPaths.Root, "build");

    /// <summary>
    /// The type part of the ID: the type for <c>T:</c>, the namespace for <c>N:</c>, and the declaring
    /// type for a member (the ID cut at its parameter list, then at the last dot).
    /// </summary>
    public string TypePart
    {
        get
        {
            string body = Id.Length > 2 ? Id[2..] : string.Empty;
            if (Kind is 'T' or 'N')
                return body;

            int parameters = body.IndexOf('(', StringComparison.Ordinal);
            string head = parameters < 0 ? body : body[..parameters];
            int lastDot = head.LastIndexOf('.');
            return lastDot < 0 ? head : head[..lastDot];
        }
    }

    /// <summary>The member name of a member ID (<c>#ctor</c> for constructors), or empty for <c>T:</c> and <c>N:</c>.</summary>
    public string MemberName
    {
        get
        {
            if (Kind is 'T' or 'N')
                return string.Empty;

            string body = Id.Length > 2 ? Id[2..] : string.Empty;
            int parameters = body.IndexOf('(', StringComparison.Ordinal);
            string head = parameters < 0 ? body : body[..parameters];
            return head[(head.LastIndexOf('.') + 1)..];
        }
    }

    /// <summary>A location the failure message can quote: <c>BannedSymbols.Time.txt:12 M:...</c>.</summary>
    public override string ToString() => $"{File}:{Line} {Id}";

    /// <summary>
    /// Parses list lines. Blank lines and lines starting with <c>//</c> are comments and never
    /// entries; <c>#</c> is deliberately not a comment, because the analyzer reads a <c>#</c> line as
    /// an entry (plan 02-03, deviation 1).
    /// </summary>
    public static IReadOnlyList<BanEntry> Parse(string file, IEnumerable<string> lines)
    {
        List<BanEntry> entries = [];
        int number = 0;
        foreach (string raw in lines)
        {
            number++;
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal))
                continue;

            int separator = line.IndexOf(';', StringComparison.Ordinal);
            string id = (separator < 0 ? line : line[..separator]).Trim();
            string message = separator < 0 ? string.Empty : line[(separator + 1)..].Trim();
            char kind = id.Length > 1 && id[1] == ':' ? id[0] : '?';
            entries.Add(new BanEntry(file, number, kind, id, message));
        }

        return entries;
    }

    /// <summary>The paths of every <c>build/</c> file matching <paramref name="pattern"/>, in a stable order.</summary>
    public static IReadOnlyList<string> ListFiles(string pattern) =>
        [.. Directory.EnumerateFiles(BuildFolder, pattern).Order(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Parses one list file.</summary>
    public static IReadOnlyList<BanEntry> LoadFile(string path) =>
        Parse(Path.GetFileName(path), System.IO.File.ReadAllLines(path));

    /// <summary>Parses every <c>build/</c> file matching <paramref name="pattern"/> (<c>BannedSymbols*.txt</c>).</summary>
    public static IReadOnlyList<BanEntry> LoadAll(string pattern) =>
        [.. ListFiles(pattern).SelectMany(LoadFile)];

    /// <summary>
    /// The framework assemblies a Core or test project can reference: every <c>System*.dll</c> and
    /// <c>Microsoft*.dll</c> of the runtime folder, loaded once. Native files in that folder are skipped.
    /// </summary>
    public static IReadOnlyList<Assembly> RuntimeAssemblies() => Runtime.Value;

    /// <summary>
    /// Whether this entry names something that exists: a <c>T:</c> by type name, an <c>N:</c> by at
    /// least one public type in the namespace, and a member by the reflection-generated ID of its
    /// declaring type (fields and events by name).
    /// </summary>
    public bool Resolves(IReadOnlyList<Assembly> assemblies)
    {
        switch (Kind)
        {
            case 'T':
                return FindType(assemblies, TypePart) is not null;
            case 'N':
                return assemblies.Any(assembly => PublicTypes(assembly).Any(type => type.Namespace == TypePart));
            case 'M' or 'P':
                Type? owner = FindType(assemblies, TypePart);
                return owner is not null && DocIdUniverse.IdsOf(owner).Contains(Id, StringComparer.Ordinal);
            case 'F':
                Type? fieldOwner = FindType(assemblies, TypePart);
                return fieldOwner?.GetField(MemberName, BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance) is not null;
            case 'E':
                Type? eventOwner = FindType(assemblies, TypePart);
                return eventOwner?.GetEvent(MemberName, BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance) is not null;
            default:
                return false;
        }
    }

    private static Type? FindType(IReadOnlyList<Assembly> assemblies, string documentationName)
    {
        // A documentation ID writes a nested type with a dot and the runtime with a plus, so try every
        // split of the name, rightmost dot first.
        for (string name = documentationName; ;)
        {
            foreach (Assembly assembly in assemblies)
            {
                Type? type = assembly.GetType(name, throwOnError: false);
                if (type is not null)
                    return type;
            }

            int dot = name.LastIndexOf('.');
            if (dot < 0)
                return null;
            name = string.Concat(name.AsSpan(0, dot), "+", name.AsSpan(dot + 1));
        }
    }

    private static IEnumerable<Type> PublicTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetExportedTypes();
        }
        catch (Exception exception) when (exception is FileNotFoundException or FileLoadException or NotSupportedException)
        {
            return [];
        }
        catch (ReflectionTypeLoadException exception)
        {
            return exception.Types.OfType<Type>().Where(type => type.IsPublic);
        }
    }

    private static IReadOnlyList<Assembly> LoadRuntimeAssemblies()
    {
        List<Assembly> assemblies = [typeof(object).Assembly];
        foreach (string file in Directory.EnumerateFiles(RuntimeEnvironment.GetRuntimeDirectory(), "*.dll"))
        {
            string name = Path.GetFileName(file);
            if (!name.StartsWith("System", StringComparison.Ordinal) && !name.StartsWith("Microsoft", StringComparison.Ordinal))
                continue;

            try
            {
                assemblies.Add(Assembly.LoadFrom(file));
            }
            catch (Exception exception) when (exception is BadImageFormatException or FileLoadException or FileNotFoundException)
            {
                // A native library that happens to share the prefix; it holds no types to resolve.
            }
        }

        return [.. assemblies.Distinct()];
    }
}
