using System.Security.Cryptography;
using System.Text.RegularExpressions;
using SavegameBunker.Core.Tests.Architecture;

namespace SavegameBunker.App.Tests;

/// <summary>
/// Guards the one resource-reference mistake that fails silently.
/// </summary>
/// <remarks>
/// A <c>{DynamicResource Foo}</c> that resolves to nothing does not throw and does not warn: the
/// property simply keeps its default value. That is how <c>PaletteRedBrush</c> shipped referenced
/// but never defined in v1: every error-severity row rendered in the ordinary foreground colour, so
/// a failed row looked exactly like a healthy one. The key has since been renamed
/// <c>SavegameBunkerDangerBrush</c> because <c>PaletteRedColor</c>/<c>PaletteRedBrush</c> collided
/// with WPF-UI's own identically-named keys, which the app's dictionary shadowed app-wide.
///
/// Scope is deliberately narrow: only the palette keys SavegameBunker owns. Keys supplied by WPF-UI
/// (<c>BodyTextBlockStyle</c>, <c>TextFillColorPrimaryBrush</c>, ...) live in that library's own
/// dictionaries and are not this project's to define, so checking them would need an allowlist to
/// keep in sync, a maintenance burden that would itself rot. The <c>Palette</c> prefix stays in the
/// guard below even though no key in this project still carries it: it also catches any app XAML
/// that names a <c>Palette*</c> key again and silently picks up WPF-UI's own palette red instead of
/// the app's. Ported from v1.0.2; the folder walk became <see cref="RepoPaths"/>.
/// </remarks>
public sealed class ResourceKeyTests
{
    private static readonly string AppDir = Path.Combine(RepoPaths.Src, "SavegameBunker.App");

    [Fact]
    public void Every_SavegameBunker_owned_palette_resource_referenced_in_XAML_is_also_defined()
    {
        string[] xamlFiles = AppXamlFiles();

        HashSet<string> defined = new(StringComparer.Ordinal);
        foreach (string file in xamlFiles)
        {
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @"x:Key=""([^""]+)"""))
                defined.Add(m.Groups[1].Value);
        }

        // The keys this project owns rather than inherits: our palette names. "Palette" has no
        // owner today (a rename removed the one key that carried it) but stays in the guard so any
        // future PaletteFoo key fails here instead of silently resolving to WPF-UI's own
        // identically-named resource.
        string[] ownedPrefixes = ["Palette", "SavegameBunker"];

        List<string> unresolved = [];
        foreach (string file in xamlFiles)
        {
            string text = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(text, @"\{(?:Dynamic|Static)Resource\s+([A-Za-z0-9_.]+)\}"))
            {
                string key = m.Groups[1].Value;
                if (!ownedPrefixes.Any(p => key.StartsWith(p, StringComparison.Ordinal)))
                    continue;

                if (!defined.Contains(key))
                    unresolved.Add($"{key} (referenced in {Path.GetFileName(file)})");
            }
        }

        Assert.Empty(unresolved.Distinct());
    }

    [Fact]
    public void Both_severity_colours_have_a_brush_to_go_with_them()
    {
        string appXaml = File.ReadAllText(Path.Combine(AppDir, "App.xaml"));

        // A Color on its own cannot be assigned to a Foreground; every severity colour needs the
        // matching SolidColorBrush or the trigger that uses it does nothing at all.
        Assert.Contains(@"x:Key=""SavegameBunkerDangerBrush""", appXaml, StringComparison.Ordinal);
        Assert.Contains(@"x:Key=""SavegameBunkerCautionBrush""", appXaml, StringComparison.Ordinal);
    }

    /// <summary>
    /// The icon dictionary and two of the three icon files are copies, not rewrites (ARCH-07): the v1 artwork carries
    /// over untouched. <c>Themes/Styles.xaml</c> left this list in plan 07-05, which cut it down to the text roles
    /// of the v2 window on the indigo tokens. <c>empty-state-icon.png</c> left it on 2026-12-17: v2 carries the same artwork at 256 px
    /// (owner). Remove this fact when <c>legacy/</c> is deleted.
    /// </summary>
    [Theory]
    [InlineData("Icons/SavegameBunkerIcons.xaml")]
    [InlineData("app.ico")]
    [InlineData("titlebar-icon.png")]
    public void Copied_resource_files_are_byte_identical_to_their_legacy_originals(string relative)
    {
        string original = Path.Combine(RepoPaths.Legacy, "SavegameBunker", relative);
        string copy = Path.Combine(AppDir, relative);

        Assert.Equal(
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(original))),
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(copy))));
    }

    /// <summary>Every <c>.xaml</c> source under the App project, leaving the build output out.</summary>
    private static string[] AppXamlFiles()
    {
        string bin = Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar;
        string obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
        return [.. Directory.GetFiles(AppDir, "*.xaml", SearchOption.AllDirectories)
            .Where(file => !file.Contains(bin, StringComparison.OrdinalIgnoreCase)
                && !file.Contains(obj, StringComparison.OrdinalIgnoreCase))];
    }
}
