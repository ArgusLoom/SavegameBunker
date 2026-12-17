using System.Windows;
using System.Windows.Media;
using Wpf.Ui.Appearance;

namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// Keeps the indigo token dictionary of UI-SPEC section 2 in step with the theme WPF-UI applies, which follows
/// the Windows light or dark setting (APP-03). <c>Themes/Tokens.Light.xaml</c> and <c>Themes/Tokens.Dark.xaml</c>
/// hold the same keys; this class swaps the one merged into <c>App.xaml</c> for the other and gives WPF-UI's own
/// controls the same accent, so a switch reaches every surface that names a token by <c>DynamicResource</c>.
/// </summary>
/// <remarks>
/// The accent is the token's own indigo, not the Windows accent colour: the brand colour is the same on every
/// machine. A high-contrast theme takes the dark column here; its own palette is not part of this plan.
/// </remarks>
internal static class ThemeTokens
{
    private const string Prefix = "pack://application:,,,/SavegameBunker.App;component/Themes/Tokens.";

    // The application whose dictionary is kept in step, so a second Attach for it adds no second handler.
    private static Application? _attached;

    /// <summary>
    /// Applies the Windows theme now and follows every later change WPF-UI reports. Call once at startup, before the
    /// first window is created; <c>SystemThemeWatcher.Watch</c> on the window reports the changes while the app runs.
    /// </summary>
    /// <param name="application">The application whose resources hold the token dictionary.</param>
    internal static void Attach(Application application)
    {
        ArgumentNullException.ThrowIfNull(application);
        if (ReferenceEquals(_attached, application))
        {
            return;
        }

        _attached = application;
        ApplicationThemeManager.Changed += (theme, _) => Apply(application, theme);
        ApplicationThemeManager.ApplySystemTheme(updateAccent: false);

        // Apply does not report a change when the theme is already the one asked for; the dictionary that App.xaml
        // starts with must still match, so it is set once directly.
        Apply(application, ApplicationThemeManager.GetAppTheme());
    }

    private static void Apply(Application application, ApplicationTheme theme)
    {
        string name = theme == ApplicationTheme.Light ? "Light" : "Dark";
        ResourceDictionary tokens = new() { Source = new Uri(Prefix + name + ".xaml", UriKind.Absolute) };

        var merged = application.Resources.MergedDictionaries;
        int index = IndexOfTokens(merged);
        if (index < 0)
        {
            merged.Add(tokens);
        }
        else
        {
            merged[index] = tokens;
        }

        // A DynamicResource inside a brush that sits in a dictionary is read once; these two brushes, which
        // ResourceKeyTests requires in App.xaml, are given the new colour here.
        SetColor(application, "SavegameBunkerDangerBrush", (Color)tokens["SavegameBunkerBadColor"]);
        SetColor(application, "SavegameBunkerCautionBrush", (Color)tokens["SavegameBunkerWarnColor"]);

        // The token is already the shade for this theme. Given one colour, the library derives lighter or darker shades from it
        // and fills its buttons and bars with those: in the dark theme they end at white. So every shade is the token.
        var accent = (Color)tokens["SavegameBunkerAccentColor"];
        ApplicationAccentColorManager.Apply(accent, accent, accent, accent);
    }

    private static void SetColor(Application application, string key, Color color)
    {
        if (application.Resources[key] is SolidColorBrush { IsFrozen: false } brush)
        {
            brush.Color = color;
        }
    }

    private static int IndexOfTokens(System.Collections.ObjectModel.Collection<ResourceDictionary> merged)
    {
        for (int i = 0; i < merged.Count; i++)
        {
            string? source = merged[i].Source?.OriginalString;
            if (source is not null && source.Contains("Themes/Tokens.", StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }
}
