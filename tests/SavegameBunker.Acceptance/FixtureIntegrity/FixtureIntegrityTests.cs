using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace SavegameBunker.Acceptance.FixtureIntegrity;

/// <summary>
/// Proves the static fixture corpus is byte-for-byte what was committed, on every run and on every
/// checkout. A Windows checkout that rewrote line endings, or a hand edit of one catalog, fails
/// here with the file named, instead of surfacing later as an unexplained contract failure.
/// </summary>
/// <remarks>
/// Infrastructure tests: no <c>Behavior</c> trait, because they pin the inputs, not an engine
/// behaviour. The hostile archives are only ever read by entry name — nothing in this class opens
/// an entry stream — because a crafted archive is dangerous exactly when something writes it to
/// disk, and only the engine under test may do that.
/// </remarks>
public sealed class FixtureIntegrityTests
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "Fixtures");

    private static string Fixture(string relativePath) => Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Entry names as stored, read without touching any entry's content.</summary>
    private static List<string> EntryNames(string relativePath)
    {
        using var zip = ZipFile.OpenRead(Fixture(relativePath));
        return zip.Entries.Select(e => e.FullName).ToList();
    }

    /// <summary>The manifest as (hash, relative path) pairs; each line is <c>&lt;hex&gt;  &lt;path&gt;</c>.</summary>
    private static List<(string Hash, string Path)> ReadManifest() =>
        File.ReadAllLines(Fixture("fixtures.sha256"))
            .Where(line => line.Length > 0)
            .Select(line =>
            {
                var split = line.IndexOf("  ", StringComparison.Ordinal);
                Assert.True(split > 0, $"malformed manifest line: '{line}'");
                return (line[..split], line[(split + 2)..]);
            })
            .ToList();

    [Fact]
    public void Every_listed_file_matches_its_hash_and_no_unlisted_file_exists()
    {
        var manifest = ReadManifest();
        Assert.NotEmpty(manifest);

        foreach (var (hash, relative) in manifest)
        {
            var actual = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Fixture(relative))));
            Assert.True(hash == actual, $"{relative}: manifest says {hash}, file hashes to {actual}");
        }

        var listed = manifest.Select(m => m.Path).ToHashSet(StringComparer.Ordinal);
        var onDisk = Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(Root, f).Replace('\\', '/'))
            .Where(f => f is not ("fixtures.sha256" or "README.md"))
            .ToList();
        var unlisted = onDisk.Where(f => !listed.Contains(f)).ToList();
        Assert.True(unlisted.Count == 0, "files not in fixtures.sha256: " + string.Join(", ", unlisted));
    }

    [Fact]
    public void The_empty_archive_and_the_empty_catalog_are_listed_in_the_manifest()
    {
        var listed = ReadManifest().Select(m => m.Path).ToHashSet(StringComparer.Ordinal);

        Assert.Contains("archives/crafted/empty.zip", listed);
        Assert.Contains("catalogs/empty-games.json", listed);
    }

    [Fact]
    public void The_nfc_and_nfd_entry_names_differ_as_utf8_bytes_and_are_equal_once_normalized()
    {
        var names = EntryNames("archives/crafted/nfc-nfd.zip");

        Assert.Equal(2, names.Count);
        var first = Encoding.UTF8.GetBytes(names[0]);
        var second = Encoding.UTF8.GetBytes(names[1]);
        Assert.False(first.AsSpan().SequenceEqual(second), "the two names are byte-identical, so the pair proves nothing");
        Assert.Equal(names[0].Normalize(NormalizationForm.FormC), names[1].Normalize(NormalizationForm.FormC));
    }

    [Fact]
    public void The_hostile_archive_holds_exactly_the_six_crafted_names()
    {
        string[] expected = ["CON", "a.", "a ", "C:x", "..\\x", "a:b"];

        var names = EntryNames("archives/crafted/hostile-names.zip");

        Assert.Equal(expected.Order(StringComparer.Ordinal), names.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void The_case_pair_archive_holds_two_entries_that_differ_only_by_case()
    {
        var names = EntryNames("archives/crafted/case-pair.zip");

        Assert.Equal(2, names.Count);
        Assert.NotEqual(names[0], names[1]);
        Assert.Equal(names[0], names[1], StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_empty_archive_has_zero_entries()
    {
        Assert.Empty(EntryNames("archives/crafted/empty.zip"));
    }
}
