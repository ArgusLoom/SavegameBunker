using SavegameBunker.Core.Paths;

namespace SavegameBunker.Core.Tests.Paths;

/// <summary>
/// CONT-03: <see cref="WindowsPathComparer"/> treats names as equal after NFC normalisation,
/// ignoring case, on every host. Tests that need Windows path literals (drive letters, UNC) are
/// the acceptance contract's BHV-PATHS-027..029; the containment tests here build their paths from
/// the host's own temp folder so they hold on Windows and Linux.
/// </summary>
public sealed class WindowsPathComparerTests
{
    private const string Nfc = "\u00E9";
    private const string Nfd = "e\u0301";

    private static readonly WindowsPathComparer Comparer = WindowsPathComparer.Instance;

    // Canary: with InvariantGlobalization on, or ICU missing, string.Normalize does nothing and
    // every NFC/NFD test below would pass or fail for the wrong reason.
    [Fact]
    public void Normalization_is_not_silently_disabled()
    {
        Assert.Equal(Nfc, Nfd.Normalize(System.Text.NormalizationForm.FormC));
        Assert.NotEqual(Nfc, Nfd);
    }

    [Theory]
    [InlineData("Save.dat", "save.dat")]
    [InlineData("SAVE.DAT", "save.dat")]
    [InlineData(Nfc, Nfd)]
    [InlineData("dir/\u00C9", "dir/e\u0301")]
    [InlineData("", "")]
    public void Names_that_Windows_treats_as_one_are_equal_with_equal_hash_codes(string a, string b)
    {
        Assert.True(Comparer.Equals(a, b));
        Assert.True(Comparer.Equals(b, a));
        Assert.Equal(Comparer.GetHashCode(a), Comparer.GetHashCode(b));
        Assert.Equal(0, Comparer.Compare(a, b));
    }

    [Theory]
    [InlineData("a", "b")]
    [InlineData("save.dat", "save.dat ")]
    [InlineData("e", Nfd)]
    public void Different_names_are_not_equal(string a, string b)
    {
        Assert.False(Comparer.Equals(a, b));
        Assert.NotEqual(0, Comparer.Compare(a, b));
    }

    [Fact]
    public void Compare_orders_names_ignoring_case()
    {
        Assert.True(Comparer.Compare("a", "B") < 0);
        Assert.True(Comparer.Compare("B", "a") > 0);
    }

    // Null behaves like StringComparer.OrdinalIgnoreCase (review 02-07).
    [Fact]
    public void Null_equals_only_null_and_sorts_first()
    {
        Assert.True(Comparer.Equals(null, null));
        Assert.False(Comparer.Equals(null, "x"));
        Assert.False(Comparer.Equals("x", null));
        Assert.Equal(0, Comparer.Compare(null, null));
        Assert.True(Comparer.Compare(null, "x") < 0);
        Assert.True(Comparer.Compare("x", null) > 0);
    }

    [Fact]
    public void GetHashCode_of_null_throws()
    {
        Assert.Throws<ArgumentNullException>(() => Comparer.GetHashCode(null!));
    }

    [Fact]
    public void A_name_with_an_unpaired_surrogate_is_compared_as_it_is_instead_of_throwing()
    {
        Assert.True(Comparer.Equals("a\uD800", "A\uD800"));
        Assert.False(Comparer.Equals("a\uD800", "a\uD801"));
        Assert.Equal(Comparer.GetHashCode("a\uD800"), Comparer.GetHashCode("A\uD800"));
    }

    [Fact]
    public void The_comparer_works_as_a_set_comparer()
    {
        var set = new HashSet<string>(Comparer) { "Save.dat" };

        Assert.False(set.Add("save.DAT"));
        Assert.Contains(Nfd, new HashSet<string>(Comparer) { Nfc });
    }

    [Fact]
    public void A_folder_contains_itself_and_everything_below_it()
    {
        string root = Path.Combine(Path.GetTempPath(), "bunker-parent");
        string below = Path.Combine(root, "a", "b");

        Assert.True(WindowsPathComparer.IsSameOrInside(root, root));
        Assert.True(WindowsPathComparer.IsSameOrInside(root + Path.DirectorySeparatorChar, root));
        Assert.True(WindowsPathComparer.IsSameOrInside(below, root));
        Assert.True(WindowsPathComparer.IsSameOrInside(below, root + Path.DirectorySeparatorChar));
    }

    [Fact]
    public void A_sibling_a_prefix_lookalike_and_a_parent_are_not_inside()
    {
        string root = Path.Combine(Path.GetTempPath(), "bunker-parent");

        Assert.False(WindowsPathComparer.IsSameOrInside(root + "xy", root));
        Assert.False(WindowsPathComparer.IsSameOrInside(Path.Combine(Path.GetTempPath(), "other"), root));
        Assert.False(WindowsPathComparer.IsSameOrInside(Path.GetTempPath(), root));
    }

    // The v1 drive-root bug: a root keeps its separator, so appending another one meant nothing was
    // ever inside it.
    [Fact]
    public void A_filesystem_root_contains_what_is_below_it()
    {
        string root = Path.GetPathRoot(Path.GetTempPath())!;
        string below = Path.Combine(Path.GetTempPath(), "x");

        Assert.True(WindowsPathComparer.IsSameOrInside(below, root));
        Assert.True(WindowsPathComparer.IsSameOrInside(root, root));
        Assert.False(WindowsPathComparer.IsSameOrInside(root, below));
    }

    [Fact]
    public void Containment_compares_after_NFC_and_ignoring_case()
    {
        string parent = Path.Combine(Path.GetTempPath(), "Caf" + Nfc);
        string child = Path.Combine(Path.GetTempPath(), "CAFE\u0301", "save.dat");

        Assert.True(WindowsPathComparer.IsSameOrInside(child, parent));
    }
}
