using System.Globalization;
using System.Reflection;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The content of the About dialog (UI-SPEC section 9, artboard 40): the product and its version, the build date and the copyright, one
/// sentence, the link to the user guide (APP-13) and the link to the log folder (APP-10). What a press of the guide link came to
/// is said here, in the dialog, because the window behind it is out of reach (BHV-UI-052). The version is the one the title bar shows, spelled by <see cref="VersionText"/>,
/// so the two never disagree (BHV-UI-244). A part the build does not know is left out together with its separator rather than shown
/// as a blank.
/// </summary>
internal sealed class AboutViewModel : ObservableObject
{
    private const string Separator = " \u00B7 ";

    /// <summary>Creates the content; <paramref name="version"/> and <paramref name="buildDate"/> are null when the build does not know them.</summary>
    public AboutViewModel(string? version, string? buildDate, Action openLogFolder, Func<GuideOpen> openGuide)
    {
        ArgumentNullException.ThrowIfNull(openLogFolder);
        ArgumentNullException.ThrowIfNull(openGuide);
        OpenGuideCommand = new AsyncRelayCommand(() => OpenGuideAsync(openGuide));
        Heading = string.IsNullOrWhiteSpace(version) ? Strings.About_Name : Strings.About_Name + " " + version;
        MetaLine = string.Join(
            Separator,
            new[]
            {
                string.IsNullOrWhiteSpace(buildDate) ? null : string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.About_Built), buildDate),
                Strings.About_Copyright,
            }.Where(part => !string.IsNullOrEmpty(part)));
        OpenLogFolderCommand = new RelayCommand(openLogFolder);
    }

    /// <summary>The product name, then the version when it is known.</summary>
    public string Heading { get; }

    /// <summary>The build date and the copyright, left out part by part when unknown.</summary>
    public string MetaLine { get; }

    /// <summary>Opens the folder of the log file.</summary>
    public RelayCommand OpenLogFolderCommand { get; }

    /// <summary>Opens the user guide and says in <see cref="GuideStatus"/> what was opened.</summary>
    public IAsyncRelayCommand OpenGuideCommand { get; }

    /// <summary>What the last press of the guide link came to; null before the first one.</summary>
    public string? GuideStatus { get; private set; }

    /// <summary>True when <see cref="GuideStatus"/> says that the guide did not open.</summary>
    public bool GuideStatusIsError { get; private set; }

    /// <summary>
    /// The version as the title bar and About word it: two numbers while the third is zero, else three. Null when the build has none.
    /// </summary>
    public static string? VersionText(Version? version) =>
        version is null ? null : version.ToString(version.Build > 0 ? 3 : 2);

    /// <summary>
    /// The content for <paramref name="assembly"/>: its version and the build date the release build stamped into it (the same
    /// <c>AssemblyMetadata</c> key v1 reads). A date the build wrote as an ISO date is shown in the app's own date format; any other
    /// text is shown as it is. A build without the stamp shows no date.
    /// </summary>
    public static AboutViewModel FromAssembly(Assembly assembly, Action openLogFolder, Func<GuideOpen> openGuide)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        string? stamped = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(attribute => attribute.Key == "BuildDate")?.Value;
        string? date = DateTime.TryParse(stamped, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed)
            ? RelativeTimeFormat.Date(parsed, CultureInfo.CurrentCulture)
            : stamped;
        return new AboutViewModel(VersionText(assembly.GetName().Version), date, openLogFolder, openGuide);
    }

    private async Task OpenGuideAsync(Func<GuideOpen> openGuide)
    {
        // The platform looks on the disk for the offline copy, so it is asked on the pool: a dead share must not freeze the window.
        GuideOpen result = await Task.Run(openGuide);
        GuideStatusIsError = result.Outcome != OpenOutcome.Opened;
        GuideStatus = GuideStatusIsError
            ? string.Format(CultureInfo.CurrentCulture, CompositeFormat.Parse(Strings.About_GuideFailed), result.Detail)
            : result.Online ? Strings.About_GuideOnline : Strings.About_GuideOpened;

        // Raised also when the words are those of the press before: a screen reader then says the line again.
        OnPropertyChanged(nameof(GuideStatusIsError));
        OnPropertyChanged(nameof(GuideStatus));
    }
}
