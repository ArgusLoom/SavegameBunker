using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Xml.Linq;
using SavegameBunker.App.Infrastructure;
using SavegameBunker.App.Tests.Harness;
using SavegameBunker.Core.Tests.Architecture;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace SavegameBunker.App.Tests;

/// <summary>
/// The indigo tokens of UI-SPEC section 2 in both themes (APP-03). Two dictionaries with one key set, a colour
/// pair that reads at 4.5 to 1, and a theme switch that reaches what a window resolves. A key missing from one
/// theme renders nothing and warns nowhere, so the key sets are compared here.
/// </summary>
[Collection(StaFixtureDefinition.Name)]
public sealed class ThemeTokensTests(StaHost host)
{
    private static readonly string[] Statuses = ["Ok", "Warn", "Bad", "Mute"];
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static string TokenFile(string theme) =>
        Path.Combine(RepoPaths.Src, "SavegameBunker.App", "Themes", $"Tokens.{theme}.xaml");

    /// <summary>Every <c>Color</c> of a token file by its key, as the colour text (<c>#FFRRGGBB</c>).</summary>
    private static Dictionary<string, string> Colors(string theme) =>
        XDocument.Load(TokenFile(theme)).Root!
            .Elements(Presentation + "Color")
            .ToDictionary(color => (string)color.Attribute(X + "Key")!, color => color.Value.Trim(), StringComparer.Ordinal);

    private static string[] Keys(string theme) =>
        [.. XDocument.Load(TokenFile(theme)).Root!
            .Elements()
            .Select(element => (string?)element.Attribute(X + "Key"))
            .OfType<string>()
            .Order(StringComparer.Ordinal)];

    private static double Luminance(string argb)
    {
        double Channel(int offset)
        {
            double value = int.Parse(argb.AsSpan(offset, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(3)) + (0.7152 * Channel(5)) + (0.0722 * Channel(7));
    }

    private static double Contrast(string foreground, string background)
    {
        double a = Luminance(foreground);
        double b = Luminance(background);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-114")]
    public void Both_themes_define_the_same_keys_and_every_colour_has_its_brush()
    {
        string[] light = Keys("Light");
        string[] dark = Keys("Dark");

        Assert.Equal(light, dark);
        Assert.True(light.Length >= 60, "the token table and the eight monogram hues are defined");
        foreach (string theme in new[] { "Light", "Dark" })
        {
            foreach (string colorKey in Colors(theme).Keys)
                Assert.Contains(colorKey[..^"Color".Length] + "Brush", Keys(theme));
        }
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    [Trait("Behavior", "BHV-UI-114")]
    public void Every_text_and_background_pair_of_the_table_reads_at_4_5_to_1_or_more(string theme)
    {
        Dictionary<string, string> c = Colors(theme);
        string[] surfaces = ["Win", "Surf", "Card2"];
        List<(string Foreground, string Background)> pairs =
        [
            .. surfaces.Select(surface => ("Text", surface)),
            ("Text", "Sel"), ("Text", "Ctl"), ("Text", "AccBg"), ("Text", "Snack"),
            .. surfaces.Select(surface => ("T2", surface)),
            .. surfaces.Select(surface => ("Accent", surface)),
            ("Accent", "Sel"), ("Accent", "AccBg"), ("Accent", "Snack"),
            ("OnAcc", "Accent"), ("OnBad", "Bad"),
            .. Statuses.SelectMany(status => surfaces.Select(surface => (status, surface))),
            ("Ok", "OkBg"), ("Warn", "WarnBg"), ("Bad", "BadBg"), ("Mute", "MuteBg"),
        ];

        List<string> failures = [];
        foreach ((string foreground, string background) in pairs)
        {
            double ratio = Contrast(c[$"SavegameBunker{foreground}Color"], c[$"SavegameBunker{background}Color"]);
            if (ratio < 4.5)
                failures.Add($"{theme}: {foreground} on {background} is {ratio:0.00}");
        }

        for (int hue = 1; hue <= 8; hue++)
        {
            double ratio = Contrast("#FFFFFFFF", c[$"SavegameBunkerMonogram{hue}Color"]);
            if (ratio < 4.5)
                failures.Add($"{theme}: white on monogram {hue} is {ratio:0.00}");
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-113")]
    public async Task Switching_the_app_theme_changes_the_window_background_the_accent_and_the_severity_brushes()
    {
        Dictionary<string, string> light = Colors("Light");
        Dictionary<string, string> dark = Colors("Dark");
        (string Window, string Accent, string Danger)[] seen = new (string, string, string)[2];

        await host.InvokeAsync(() =>
        {
            ThemeTokens.Attach(Application.Current);
            ApplicationTheme before = ApplicationThemeManager.GetAppTheme();

            try
            {
                ApplicationThemeManager.Apply(ApplicationTheme.Light, WindowBackdropType.None, updateAccent: false);
                seen[0] = Resolved();
                ApplicationThemeManager.Apply(ApplicationTheme.Dark, WindowBackdropType.None, updateAccent: false);
                seen[1] = Resolved();
            }
            finally
            {
                ApplicationThemeManager.Apply(before, WindowBackdropType.None, updateAccent: false);
            }
        });

        Assert.Equal(light["SavegameBunkerWinColor"], seen[0].Window);
        Assert.Equal(light["SavegameBunkerAccentColor"], seen[0].Accent);
        Assert.Equal(light["SavegameBunkerBadColor"], seen[0].Danger);
        Assert.Equal(dark["SavegameBunkerWinColor"], seen[1].Window);
        Assert.Equal(dark["SavegameBunkerAccentColor"], seen[1].Accent);
        Assert.Equal(dark["SavegameBunkerBadColor"], seen[1].Danger);

        static (string Window, string Accent, string Danger) Resolved() =>
        (
            ((SolidColorBrush)Application.Current.FindResource("SavegameBunkerWinBrush")).Color.ToString(CultureInfo.InvariantCulture),
            ApplicationAccentColorManager.SystemAccent.ToString(CultureInfo.InvariantCulture),
            ((SolidColorBrush)Application.Current.FindResource("SavegameBunkerDangerBrush")).Color.ToString(CultureInfo.InvariantCulture)
        );
    }

    [Fact]
    [Trait("Behavior", "BHV-UI-113")]
    public async Task Attaching_follows_the_windows_setting_at_start()
    {
        string expected = "";
        string resolved = "";

        await host.InvokeAsync(() =>
        {
            ApplicationTheme before = ApplicationThemeManager.GetAppTheme();
            try
            {
                ThemeTokens.Attach(Application.Current);
                SystemTheme system = ApplicationThemeManager.GetSystemTheme();
                ApplicationTheme app = ApplicationThemeManager.GetAppTheme();
                if (system is SystemTheme.Light or SystemTheme.Dark)
                    Assert.Equal(system == SystemTheme.Dark ? ApplicationTheme.Dark : ApplicationTheme.Light, app);

                string theme = app == ApplicationTheme.Light ? "Light" : "Dark";
                expected = Colors(theme)["SavegameBunkerWinColor"];
                resolved = ((SolidColorBrush)Application.Current.FindResource("SavegameBunkerWinBrush")).Color.ToString(CultureInfo.InvariantCulture);
            }
            finally
            {
                ApplicationThemeManager.Apply(before, WindowBackdropType.None, updateAccent: false);
            }
        });

        Assert.Equal(expected, resolved);
    }
}
