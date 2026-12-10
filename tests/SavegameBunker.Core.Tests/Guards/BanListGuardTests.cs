namespace SavegameBunker.Core.Tests.Guards;

/// <summary>
/// The guards that keep the ban lists honest (ARCH-05, T-02-11). The banned-API analyzer ignores an ID
/// that resolves to nothing and never notices a member it was never told about, so these tests do
/// both jobs: every list entry must resolve, and every public constructor, method and property of
/// the default-deny types must be classified exactly once, as banned or as reviewed read-only
/// (<c>build/ReadOnlyApis.txt</c>). A new overload in a future SDK fails here until someone
/// classifies it. The checks compare sets, so the order of entries never changes a verdict.
/// </summary>
public sealed class BanListGuardTests
{
    private const string ReadOnlyFile = "ReadOnlyApis.txt";
    private const string UiFile = "BannedSymbols.Ui.txt";

    private static IReadOnlyList<BanEntry> AllBans => BanEntry.LoadAll("BannedSymbols.*.txt");

    private static IReadOnlyList<BanEntry> ReadOnlyEntries =>
        BanEntry.LoadFile(Path.Combine(BanEntry.BuildFolder, ReadOnlyFile));

    [Fact]
    public void Every_list_file_has_at_least_one_entry()
    {
        IReadOnlyList<string> files = [.. BanEntry.ListFiles("BannedSymbols.*.txt"), Path.Combine(BanEntry.BuildFolder, ReadOnlyFile)];
        Assert.True(files.Count > 1, "No ban list files found under build/.");

        Dictionary<string, IReadOnlyList<string>> lines = files.ToDictionary(
            file => Path.GetFileName(file),
            file => (IReadOnlyList<string>)System.IO.File.ReadAllLines(file),
            StringComparer.OrdinalIgnoreCase);

        IReadOnlyList<string> empty = ListsWithoutEntries(lines);
        Assert.True(empty.Count == 0, "List files without a single entry: " + string.Join(", ", empty));
    }

    [Fact]
    public void A_list_file_with_only_comments_counts_as_empty()
    {
        Dictionary<string, IReadOnlyList<string>> lines = new(StringComparer.Ordinal)
        {
            ["Comments.txt"] = ["// a header", "", "   ", "// M:System.IO.File.Delete(System.String)"],
            ["Filled.txt"] = ["// a header", "M:System.IO.File.Delete(System.String);message"],
        };

        Assert.Equal(["Comments.txt"], ListsWithoutEntries(lines));
    }

    [Fact]
    public void Comment_lines_are_never_entries_and_the_message_is_split_off()
    {
        IReadOnlyList<BanEntry> entries = BanEntry.Parse(
            "Sample.txt",
            ["// M:System.IO.File.Delete(System.String)", "", "M:System.IO.File.Copy(System.String,System.String);Use IFileOperations", "T:System.IO.FileStream"]);

        Assert.Equal(2, entries.Count);
        Assert.Equal(3, entries[0].Line);
        Assert.Equal("M:System.IO.File.Copy(System.String,System.String)", entries[0].Id);
        Assert.Equal("Use IFileOperations", entries[0].Message);
        Assert.Equal("System.IO.File", entries[0].TypePart);
        Assert.Equal('T', entries[1].Kind);
        Assert.Equal("System.IO.FileStream", entries[1].TypePart);
    }

    [Fact]
    public void Every_entry_of_the_Core_lists_resolves()
    {
        IReadOnlyList<System.Reflection.Assembly> assemblies = BanEntry.RuntimeAssemblies();
        IReadOnlyList<BanEntry> entries = [.. AllBans.Where(entry => !string.Equals(entry.File, UiFile, StringComparison.OrdinalIgnoreCase))];
        Assert.NotEmpty(entries);

        IReadOnlyList<string> unresolved = [.. entries.Where(entry => !entry.Resolves(assemblies)).Select(entry => entry.ToString())];
        Assert.True(unresolved.Count == 0, "Entries that resolve to no symbol:" + Environment.NewLine + string.Join(Environment.NewLine, unresolved));
    }

    [Fact]
    public void Every_default_deny_member_is_banned_or_reviewed_read_only()
    {
        DefaultDenyVerdict verdict = Classify(Universe(), AllBans.Select(entry => entry.Id), ReadOnlyEntries.Select(entry => entry.Id));

        Assert.True(
            verdict.Unclassified.Count == 0,
            "Members of the default-deny types that are neither banned nor in build/ReadOnlyApis.txt:"
            + Environment.NewLine + string.Join(Environment.NewLine, verdict.Unclassified));
    }

    [Fact]
    public void ReadOnlyApis_and_the_bans_do_not_overlap()
    {
        DefaultDenyVerdict verdict = Classify(Universe(), AllBans.Select(entry => entry.Id), ReadOnlyEntries.Select(entry => entry.Id));

        Assert.True(
            verdict.Overlap.Count == 0,
            "Entries of build/ReadOnlyApis.txt that are also banned (directly or through a T: ban):"
            + Environment.NewLine + string.Join(Environment.NewLine, verdict.Overlap));
    }

    [Fact]
    public void Every_ReadOnlyApis_entry_exists_in_the_universe()
    {
        DefaultDenyVerdict verdict = Classify(Universe(), AllBans.Select(entry => entry.Id), ReadOnlyEntries.Select(entry => entry.Id));

        Assert.True(
            verdict.Stale.Count == 0,
            "Entries of build/ReadOnlyApis.txt that name no member of the default-deny types:"
            + Environment.NewLine + string.Join(Environment.NewLine, verdict.Stale));
    }

    [Fact]
    public void No_id_is_listed_twice_across_the_ban_lists_and_ReadOnlyApis()
    {
        IReadOnlyList<string> duplicates =
        [
            .. AllBans.Concat(ReadOnlyEntries)
                .GroupBy(entry => entry.Id, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key + " in " + string.Join(", ", group.Select(entry => entry.File + ":" + entry.Line.ToString(System.Globalization.CultureInfo.InvariantCulture)))),
        ];

        Assert.True(duplicates.Count == 0, "IDs classified more than once:" + Environment.NewLine + string.Join(Environment.NewLine, duplicates));
    }

    [Fact]
    public void Types_just_outside_ARCH_05s_seven_are_inside_the_universe()
    {
        // ARCH-05 names seven types; StreamWriter and Path sit right next to them and are the usual way
        // around a File-only ban, so the default-deny universe must include them.
        Assert.Contains(typeof(StreamWriter), DocIdUniverse.Types);
        Assert.Contains(typeof(Path), DocIdUniverse.Types);
        Assert.Contains(Universe(), pair => pair.Key.StartsWith("M:System.IO.StreamWriter.#ctor(", StringComparison.Ordinal));
        Assert.Contains(Universe(), pair => pair.Key.StartsWith("M:System.IO.Path.GetTempFileName", StringComparison.Ordinal));
    }

    [Fact]
    public void The_verdict_does_not_depend_on_the_order_of_the_inputs()
    {
        // universe: a and b belong to X, c to Y; Y is banned as a type, a is read-only, z is stale.
        Dictionary<string, string> universe = new(StringComparer.Ordinal)
        {
            ["M:X.a"] = "T:X",
            ["M:X.b"] = "T:X",
            ["M:Y.c"] = "T:Y",
        };
        string[] bans = ["T:Y", "M:X.q"];
        string[] readOnly = ["M:X.a", "M:Z.z", "M:Y.c"];

        DefaultDenyVerdict forward = Classify(universe, bans, readOnly);
        DefaultDenyVerdict reversed = Classify(universe.Reverse().ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal), bans.Reverse(), readOnly.Reverse());

        Assert.Equal(["M:X.b"], forward.Unclassified);
        Assert.Equal(["M:Z.z"], forward.Stale);
        Assert.Equal(["M:Y.c"], forward.Overlap);
        Assert.Equal(forward.Unclassified, reversed.Unclassified);
        Assert.Equal(forward.Stale, reversed.Stale);
        Assert.Equal(forward.Overlap, reversed.Overlap);
    }

    /// <summary>The names of the lists whose lines hold no entry once comments and blanks are dropped.</summary>
    private static IReadOnlyList<string> ListsWithoutEntries(IReadOnlyDictionary<string, IReadOnlyList<string>> linesByFile) =>
        [.. linesByFile.Where(pair => BanEntry.Parse(pair.Key, pair.Value).Count == 0).Select(pair => pair.Key).Order(StringComparer.Ordinal)];

    /// <summary>Every universe ID with the <c>T:</c> ID of its declaring type.</summary>
    private static Dictionary<string, string> Universe()
    {
        Dictionary<string, string> universe = new(StringComparer.Ordinal);
        foreach (Type type in DocIdUniverse.Types)
        {
            foreach (string id in DocIdUniverse.IdsOf(type))
                universe.TryAdd(id, DocIdUniverse.TypeId(type));
        }

        return universe;
    }

    /// <summary>
    /// Classifies the universe against the ban IDs and the read-only IDs. A member is banned when its
    /// own ID or its declaring type's <c>T:</c> ID is a ban.
    /// </summary>
    private static DefaultDenyVerdict Classify(
        IReadOnlyDictionary<string, string> universe, IEnumerable<string> bannedIds, IEnumerable<string> readOnlyIds)
    {
        HashSet<string> banned = new(bannedIds, StringComparer.Ordinal);
        HashSet<string> readOnly = new(readOnlyIds, StringComparer.Ordinal);

        bool IsBanned(string id) =>
            banned.Contains(id) || (universe.TryGetValue(id, out string? owner) && banned.Contains(owner));

        return new DefaultDenyVerdict(
            [.. universe.Keys.Where(id => !IsBanned(id) && !readOnly.Contains(id)).Order(StringComparer.Ordinal)],
            [.. readOnly.Where(IsBanned).Order(StringComparer.Ordinal)],
            [.. readOnly.Where(id => !universe.ContainsKey(id)).Order(StringComparer.Ordinal)]);
    }

    private sealed record DefaultDenyVerdict(
        IReadOnlyList<string> Unclassified, IReadOnlyList<string> Overlap, IReadOnlyList<string> Stale);
}
