using System.IO;
using SavegameBunker.Core.Paths;
using Xunit;

namespace SavegameBunker.Tests.SharedContracts;

/// <summary>
/// The facts every <see cref="IPathCanonicalizer"/> must hold (CONT-09). The file lives once in
/// <c>tests/Shared</c> and is compiled into Core.Tests (against <c>PortablePathCanonicalizer</c>, on
/// Windows and Linux) and into App.Tests (against <c>WindowsPathCanonicalizer</c>), so the portable
/// implementation cannot drift from the Windows one on the facts both can express. A subclass only
/// supplies <see cref="Create"/>.
/// </summary>
/// <remarks>
/// The contract is fail closed: relative, empty, cyclic and unresolvable input returns
/// <see langword="null"/>, never the input. Link tests skip with a <c>platform: symlink ...</c>
/// reason when the machine cannot create a link, instead of passing without checking anything.
/// </remarks>
public abstract class PathCanonicalizerContract
{
    /// <summary>The implementation under test.</summary>
    protected abstract IPathCanonicalizer Create();

    [Fact]
    public void An_existing_directory_returns_a_fully_qualified_path_and_is_idempotent()
    {
        using var scratch = new Scratch();
        string dir = scratch.Dir("a");

        string? result = Create().Canonicalize(dir);

        Assert.NotNull(result);
        Assert.True(Path.IsPathFullyQualified(result));
        Assert.Equal(result, Create().Canonicalize(result));
    }

    [Fact]
    public void An_existing_file_returns_its_fully_qualified_path()
    {
        using var scratch = new Scratch();
        string file = scratch.FileIn("a", "save.dat");

        string? result = Create().Canonicalize(file);

        Assert.NotNull(result);
        Assert.True(Path.IsPathFullyQualified(result));
        Assert.Equal("save.dat", Path.GetFileName(result));
    }

    [Fact]
    public void A_trailing_separator_does_not_change_the_result()
    {
        using var scratch = new Scratch();
        string dir = scratch.Dir("a");

        Assert.Equal(
            Create().Canonicalize(dir),
            Create().Canonicalize(dir + Path.DirectorySeparatorChar));
    }

    [Fact]
    public void A_missing_leaf_under_an_existing_directory_is_the_canonical_parent_plus_the_leaf()
    {
        using var scratch = new Scratch();
        string parent = scratch.Dir("a");
        string? canonicalParent = Create().Canonicalize(parent);
        Assert.NotNull(canonicalParent);

        string? result = Create().Canonicalize(Path.Combine(parent, "not-yet"));

        Assert.Equal(Path.Combine(canonicalParent, "not-yet"), result);
    }

    [Fact]
    public void Several_missing_segments_are_appended_unchanged()
    {
        using var scratch = new Scratch();
        string parent = scratch.Dir("a");
        string? canonicalParent = Create().Canonicalize(parent);
        Assert.NotNull(canonicalParent);

        string? result = Create().Canonicalize(Path.Combine(parent, "One", "Two", "three.txt"));

        Assert.Equal(Path.Combine(canonicalParent, "One", "Two", "three.txt"), result);
    }

    [Fact]
    public void Dot_dot_segments_resolve_like_the_simplified_path()
    {
        using var scratch = new Scratch();
        string b = scratch.Dir("a", "b");
        string c = scratch.Dir("a", "c");

        string? viaDotDot = Create().Canonicalize(Path.Combine(b, "..", "c"));

        Assert.NotNull(viaDotDot);
        Assert.Equal(Create().Canonicalize(c), viaDotDot);
    }

    [Theory]
    [InlineData("a/b")]
    [InlineData("save.dat")]
    [InlineData(".")]
    [InlineData("..")]
    public void A_relative_path_returns_null(string path)
    {
        Assert.Null(Create().Canonicalize(path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_path_returns_null(string path)
    {
        Assert.Null(Create().Canonicalize(path));
    }

    [Fact]
    public void A_directory_link_resolves_to_the_targets_canonical_path()
    {
        using var scratch = new Scratch();
        string target = scratch.Dir("target");
        string link = scratch.Link("link", target);

        string? viaLink = Create().Canonicalize(link);

        Assert.NotNull(viaLink);
        Assert.Equal(Create().Canonicalize(target), viaLink);
        Assert.Equal("target", Path.GetFileName(viaLink)); // the link name never survives
    }

    [Fact]
    public void A_file_below_a_directory_link_resolves_to_the_file_in_the_target()
    {
        using var scratch = new Scratch();
        string target = scratch.Dir("target");
        scratch.FileIn("target", "save.dat");
        string link = scratch.Link("link", target);

        string? viaLink = Create().Canonicalize(Path.Combine(link, "save.dat"));
        string? direct = Create().Canonicalize(Path.Combine(target, "save.dat"));

        Assert.NotNull(viaLink);
        Assert.Equal(direct, viaLink);
    }

    [Fact]
    public void A_missing_leaf_below_a_directory_link_is_the_targets_canonical_path_plus_the_leaf()
    {
        using var scratch = new Scratch();
        string target = scratch.Dir("target");
        string link = scratch.Link("link", target);
        string? canonicalTarget = Create().Canonicalize(target);
        Assert.NotNull(canonicalTarget);

        string? result = Create().Canonicalize(Path.Combine(link, "not-yet", "save.dat"));

        Assert.Equal(Path.Combine(canonicalTarget, "not-yet", "save.dat"), result);
    }

    [Fact]
    public void A_dangling_link_resolves_to_its_missing_target_plus_the_rest()
    {
        using var scratch = new Scratch();
        string missing = Path.Combine(scratch.Root, "gone");
        string link = scratch.Link("dangling", missing);
        string? canonicalRoot = Create().Canonicalize(scratch.Root);
        Assert.NotNull(canonicalRoot);

        string? result = Create().Canonicalize(Path.Combine(link, "x"));

        Assert.Equal(Path.Combine(canonicalRoot, "gone", "x"), result);
    }

    [Fact]
    public void A_link_cycle_returns_null()
    {
        using var scratch = new Scratch();
        string a = Path.Combine(scratch.Root, "a");
        string b = Path.Combine(scratch.Root, "b");
        scratch.Link("a", b);
        scratch.Link("b", a);

        Assert.Null(Create().Canonicalize(Path.Combine(a, "x")));
        Assert.Null(Create().Canonicalize(a));
    }

    [Fact]
    public void A_path_on_a_drive_letter_that_does_not_exist_returns_null()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Skip("platform: windows-paths drive letters are only meaningful on Windows");

        char? unused = null;
        for (char letter = 'Z'; letter >= 'D'; letter--)
        {
            if (!Directory.Exists(letter + @":\"))
            {
                unused = letter;
                break;
            }
        }

        if (unused is null)
            Assert.Skip("platform: windows-paths every drive letter from D to Z is in use");

        Assert.Null(Create().Canonicalize(unused + @":\Games\Saves"));
        Assert.Null(Create().Canonicalize(unused + @":\"));
    }

    /// <summary>A scratch folder under the temp path, deleted with everything in it when disposed.</summary>
    private sealed class Scratch : IDisposable
    {
        public Scratch()
        {
            Root = Path.Combine(Path.GetTempPath(), "sgb-canon-" + Guid.NewGuid().ToString("N")[..12]);
            System.IO.Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public string Dir(params string[] segments)
        {
            string path = Path.Combine([Root, .. segments]);
            System.IO.Directory.CreateDirectory(path);
            return path;
        }

        public string FileIn(params string[] directoryThenName)
        {
            string path = Path.Combine([Root, .. directoryThenName]);
            System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            System.IO.File.WriteAllText(path, "x");
            return path;
        }

        /// <summary>Creates a directory link; the test skips when this machine cannot create one.</summary>
        public string Link(string name, string target)
        {
            string link = Path.Combine(Root, name);
            try
            {
                System.IO.Directory.CreateSymbolicLink(link, target);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Assert.Skip($"platform: symlink could not be created ({ex.GetType().Name} 0x{(uint)ex.HResult:X8})");
            }

            return link;
        }

        public void Dispose()
        {
            try
            {
                System.IO.Directory.Delete(Root, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A leftover folder under the temp path is harmless; cleanup must not fail the test.
            }
        }
    }
}
