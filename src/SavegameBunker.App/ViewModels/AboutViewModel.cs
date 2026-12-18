#pragma warning disable CA1822 // Red stub: the members read nothing yet.
using System.Reflection;
using CommunityToolkit.Mvvm.Input;

namespace SavegameBunker.App.ViewModels;

/// <summary>The content of the About dialog (UI-SPEC section 9, artboard 40): the product, its version and build date, one sentence and the link to the log folder.</summary>
internal sealed class AboutViewModel
{
    private readonly Action _openLogFolder;

    /// <summary>Creates the content; <paramref name="version"/> and <paramref name="buildDate"/> are null when the build does not know them.</summary>
    public AboutViewModel(string? version, string? buildDate, Action openLogFolder)
    {
        ArgumentNullException.ThrowIfNull(openLogFolder);
        _openLogFolder = openLogFolder;
        _ = (version, buildDate);
        OpenLogFolderCommand = new RelayCommand(() => _ = _openLogFolder);
    }

    /// <summary>The product name, then the version when it is known.</summary>
    public string Heading => string.Empty;

    /// <summary>The build date and the copyright, left out part by part when unknown.</summary>
    public string MetaLine => string.Empty;

    /// <summary>One sentence about what the app does.</summary>
    public string Sentence => string.Empty;

    /// <summary>The text of the link to the log folder.</summary>
    public string LogFolderText => string.Empty;

    /// <summary>Opens the folder of the log file.</summary>
    public RelayCommand OpenLogFolderCommand { get; }

    /// <summary>The version as About words it: the three numbers, or null when the build has none.</summary>
    public static string? VersionText(Version? version) => null;

    /// <summary>The content for the running <paramref name="assembly"/>: its version and the build date its build stamped.</summary>
    public static AboutViewModel FromAssembly(Assembly assembly, Action openLogFolder)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        return new AboutViewModel(null, null, openLogFolder);
    }
}
