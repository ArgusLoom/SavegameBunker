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
    /// The numbered lines of a C# file without the lines that are comment and nothing else: a line whose
    /// first characters are <c>//</c> (which includes XML doc comments), and a line wholly inside a block
    /// comment. A line that holds any code is kept whole, comment text included, so code before or after
    /// a <c>/* ... */</c> span is still scanned; the filter may report too much but never drops code.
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
            (bool hasCode, inBlock) = Scan(line, inBlock);
            if (hasCode)
                code.Add((number, line));
        }

        return code;
    }

    // Walks one line: whether any code is on it outside comments, and whether a block comment is still
    // open at its end. Strings are not parsed; a "/*" inside a literal at worst keeps a line that is code anyway.
    private static (bool HasCode, bool InBlock) Scan(string line, bool inBlock)
    {
        bool hasCode = false;
        int position = 0;
        while (position < line.Length)
        {
            if (inBlock)
            {
                int end = line.IndexOf("*/", position, StringComparison.Ordinal);
                if (end < 0)
                    return (hasCode, true);

                inBlock = false;
                position = end + 2;
                continue;
            }

            if (char.IsWhiteSpace(line[position]))
            {
                position++;
                continue;
            }

            if (string.CompareOrdinal(line, position, "//", 0, 2) == 0)
                return (hasCode, false);

            if (string.CompareOrdinal(line, position, "/*", 0, 2) == 0)
            {
                inBlock = true;
                position += 2;
                continue;
            }

            hasCode = true;
            position++;
        }

        return (hasCode, inBlock);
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
