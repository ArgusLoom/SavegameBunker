using SavegameBunker.Core.Tests.Architecture;

namespace SavegameBunker.Core.Tests.Guards;

/// <summary>
/// Reads repository files as data for the guards that pin an allowlist (plan 02-04): the exemption,
/// P/Invoke and exempt-folder tests. Files under <c>bin/</c> and <c>obj/</c> are never repository
/// content, so they are never enumerated.
/// </summary>
internal static class SourceScan
{
    /// <summary>Every file under <paramref name="folder"/> matching <paramref name="pattern"/>, outside bin and obj, in a stable order.</summary>
    public static IReadOnlyList<string> Files(string folder, string pattern)
    {
        string bin = Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar;
        string obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
        return
        [
            .. Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories)
                .Where(file => !file.Contains(bin, StringComparison.OrdinalIgnoreCase)
                    && !file.Contains(obj, StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.OrdinalIgnoreCase),
        ];
    }

    /// <summary>
    /// The numbered lines of a C# file without comment lines: a line whose first characters are
    /// <c>//</c> (which includes XML doc comments), and the lines of a block comment that starts a
    /// line with <c>/*</c>. A trailing comment stays in the line, so a token hidden behind a comment
    /// marker on a code line is still found.
    /// </summary>
    public static IReadOnlyList<(int Line, string Text)> CodeLines(string path) => CodeLines(System.IO.File.ReadAllLines(path));

    /// <summary>The same comment filter over lines already in memory.</summary>
    public static IReadOnlyList<(int Line, string Text)> CodeLines(IEnumerable<string> lines)
    {
        List<(int, string)> code = [];
        bool inBlock = false;
        int number = 0;
        foreach (string line in lines)
        {
            number++;
            string trimmed = line.TrimStart();
            if (inBlock)
            {
                inBlock = !trimmed.Contains("*/", StringComparison.Ordinal);
                continue;
            }

            if (trimmed.StartsWith("//", StringComparison.Ordinal))
                continue;

            if (trimmed.StartsWith("/*", StringComparison.Ordinal))
            {
                inBlock = !trimmed.Contains("*/", StringComparison.Ordinal);
                continue;
            }

            code.Add((number, line));
        }

        return code;
    }

    /// <summary>
    /// Whether <paramref name="line"/> contains <paramref name="token"/> not preceded by an identifier
    /// character, so <c>File.Delete(</c> matches <c>System.IO.File.Delete(</c> but not <c>MyFile.Delete(</c>.
    /// </summary>
    public static bool ContainsToken(string line, string token)
    {
        for (int start = line.IndexOf(token, StringComparison.Ordinal); start >= 0; start = line.IndexOf(token, start + 1, StringComparison.Ordinal))
        {
            if (start == 0 || !(char.IsLetterOrDigit(line[start - 1]) || line[start - 1] == '_'))
                return true;
        }

        return false;
    }

    /// <summary>The repository-relative path of <paramref name="file"/> with forward slashes.</summary>
    public static string Relative(string file) => RepoPaths.Relative(file);
}
