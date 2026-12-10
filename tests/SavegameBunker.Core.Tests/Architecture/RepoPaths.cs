namespace SavegameBunker.Core.Tests.Architecture;

/// <summary>
/// Locates the repository and its project files for the architecture tests. The root is found by
/// walking up from the test assembly to the folder that holds <c>global.json</c>, so the tests
/// work from any build output folder and on any checkout location.
/// </summary>
internal static class RepoPaths
{
    private static readonly Lazy<string> RootPath = new(FindRoot);

    /// <summary>The repository root (the folder holding <c>global.json</c>).</summary>
    public static string Root => RootPath.Value;

    /// <summary>The shipping v2 projects.</summary>
    public static string Src => Path.Combine(Root, "src");

    /// <summary>The v2 test projects.</summary>
    public static string Tests => Path.Combine(Root, "tests");

    /// <summary>The frozen v1 code (ARCH-01).</summary>
    public static string Legacy => Path.Combine(Root, "legacy");

    /// <summary>
    /// Every v2 project file: each <c>*.csproj</c> under <c>src/</c> and <c>tests/</c> except
    /// <c>tests/fixtures/**</c>, whose projects are deliberately broken inputs of other tests and
    /// carry their own props.
    /// </summary>
    public static IReadOnlyList<string> V2ProjectFiles()
    {
        string fixtures = Path.Combine(Tests, "fixtures") + Path.DirectorySeparatorChar;
        return [.. ProjectFilesUnder(Src)
            .Concat(ProjectFilesUnder(Tests))
            .Where(file => !file.StartsWith(fixtures, StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Every <c>*.csproj</c> under <c>src/</c>, in a stable order.</summary>
    public static IReadOnlyList<string> SrcProjectFiles() =>
        [.. ProjectFilesUnder(Src).Order(StringComparer.OrdinalIgnoreCase)];

    /// <summary>A repository-relative path with forward slashes, for readable failure messages.</summary>
    public static string Relative(string path) =>
        Path.GetRelativePath(Root, path).Replace('\\', '/');

    private static IEnumerable<string> ProjectFilesUnder(string folder)
    {
        string binSegment = Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar;
        string objSegment = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(folder, "*.csproj", SearchOption.AllDirectories)
            .Where(file => !file.Contains(binSegment, StringComparison.OrdinalIgnoreCase)
                && !file.Contains(objSegment, StringComparison.OrdinalIgnoreCase));
    }

    private static string FindRoot()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "global.json")))
                return folder.FullName;
        }

        throw new InvalidOperationException(
            $"No global.json found above '{AppContext.BaseDirectory}'; the architecture tests need the repository checkout.");
    }
}
