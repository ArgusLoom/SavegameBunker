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
    /// a <c>/* ... */</c> span is still scanned. String and character literals are skipped, so a comment
    /// opener inside one is text; a line inside a multi-line literal counts as code. The filter may report
    /// too much but never drops code.
    /// </summary>
    public static IReadOnlyList<(int Line, string Text)> CodeLines(string path) => CodeLines(System.IO.File.ReadAllLines(path));

    /// <summary>The same comment filter over lines already in memory.</summary>
    public static IReadOnlyList<(int Line, string Text)> CodeLines(IEnumerable<string> lines)
    {
        List<(int, string)> code = [];
        Open open = Open.None;
        int rawQuotes = 0;
        int number = 0;
        foreach (string line in lines)
        {
            number++;
            bool hasCode;
            (hasCode, open, rawQuotes) = Scan(line, open, rawQuotes);
            if (hasCode)
                code.Add((number, line));
        }

        return code;
    }

    // What is still open at the end of a line: nothing, a block comment, or a literal that may span lines.
    private enum Open
    {
        None,
        Block,
        Verbatim,
        Raw,
    }

    // Walks one line: whether any code is on it outside comments, and what is still open at its end.
    // A regular string or character literal cannot span lines, so it never carries over.
    private static (bool HasCode, Open Open, int RawQuotes) Scan(string line, Open open, int rawQuotes)
    {
        bool hasCode = open is Open.Verbatim or Open.Raw;
        int position = 0;
        while (position < line.Length)
        {
            switch (open)
            {
                case Open.Block:
                    int end = line.IndexOf("*/", position, StringComparison.Ordinal);
                    if (end < 0)
                        return (hasCode, open, rawQuotes);

                    open = Open.None;
                    position = end + 2;
                    continue;

                case Open.Verbatim:
                    int quote = line.IndexOf('"', position);
                    if (quote < 0)
                        return (hasCode, open, rawQuotes);

                    if (quote + 1 < line.Length && line[quote + 1] == '"')
                    {
                        position = quote + 2; // "" is an escaped quote inside a verbatim string
                        continue;
                    }

                    open = Open.None;
                    position = quote + 1;
                    continue;

                case Open.Raw:
                    int close = line.IndexOf(new string('"', rawQuotes), position, StringComparison.Ordinal);
                    if (close < 0)
                        return (hasCode, open, rawQuotes);

                    open = Open.None;
                    position = close + rawQuotes;
                    continue;
            }

            char current = line[position];
            if (char.IsWhiteSpace(current))
            {
                position++;
                continue;
            }

            if (string.CompareOrdinal(line, position, "//", 0, 2) == 0)
                return (hasCode, Open.None, 0);

            if (string.CompareOrdinal(line, position, "/*", 0, 2) == 0)
            {
                open = Open.Block;
                position += 2;
                continue;
            }

            hasCode = true;
            if (current == '"')
            {
                int run = 0;
                while (position + run < line.Length && line[position + run] == '"')
                    run++;

                if (run >= 3)
                {
                    open = Open.Raw;
                    rawQuotes = run;
                    position += run;
                }
                else if (IsVerbatimPrefix(line, position))
                {
                    open = Open.Verbatim;
                    position++;
                }
                else
                {
                    position = SkipLiteral(line, position + 1, '"');
                }

                continue;
            }

            if (current == '\'')
            {
                position = SkipLiteral(line, position + 1, '\'');
                continue;
            }

            position++;
        }

        return (hasCode, open, rawQuotes);
    }

    // @"..." and its interpolated forms $@"..." and @$"...".
    private static bool IsVerbatimPrefix(string line, int quote) =>
        quote > 0 && (line[quote - 1] == '@' || (quote > 1 && line[quote - 1] == '$' && line[quote - 2] == '@'));

    // The position after the closing delimiter of a regular string or character literal, honouring
    // backslash escapes; the end of the line when it is not closed.
    private static int SkipLiteral(string line, int position, char delimiter)
    {
        while (position < line.Length)
        {
            if (line[position] == '\\')
            {
                position += 2;
                continue;
            }

            if (line[position] == delimiter)
                return position + 1;

            position++;
        }

        return line.Length;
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
