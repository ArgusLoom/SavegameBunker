using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The content of the Change save folder dialog (UI-SPEC section 9, artboard 30): the game's present save folder with its problem, and
/// the field for the new one with its live check, and the PCGamingWiki link. The field, Browse and the status line are the folder-choice
/// view model of the first backup; this class adds what is shown above and below them. It holds no wording of its own.
/// </summary>
internal sealed partial class ChangeSaveFolderViewModel : ObservableObject
{
    /// <summary>Creates the content.</summary>
    /// <param name="gameName">The game's name.</param>
    /// <param name="currentFolder">The present save folder as the engine expands it, or as written when it does not expand.</param>
    /// <param name="problem">What is wrong with it in words (the notice of the game), or null when nothing is.</param>
    /// <param name="choice">The field, Browse and the live check of the new folder.</param>
    /// <param name="platform">Opens the PCGamingWiki search for the game.</param>
    public ChangeSaveFolderViewModel(string gameName, string currentFolder, string? problem, FolderChoiceViewModel choice, IShellPlatform platform)
    {
        ArgumentNullException.ThrowIfNull(gameName);
        ArgumentNullException.ThrowIfNull(currentFolder);
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(platform);
        WikiCommand = new RelayCommand(() => WikiMessage = WikiLookup.Open(platform, gameName));
        GameName = gameName;
        CurrentFolder = currentFolder;
        Problem = problem;
        Choice = choice;
    }

    /// <summary>The game's name.</summary>
    public string GameName { get; }

    /// <summary>The present save folder.</summary>
    public string CurrentFolder { get; }

    /// <summary>What is wrong with the present folder, or null.</summary>
    public string? Problem { get; }

    /// <summary>The PCGamingWiki lookup of this game.</summary>
    public RelayCommand WikiCommand { get; }

    /// <summary>Why PCGamingWiki did not open, worded; null while there is nothing to say.</summary>
    [ObservableProperty]
    public partial string? WikiMessage { get; private set; }

    /// <summary>The new folder's field, Browse, status line and Use button state.</summary>
    public FolderChoiceViewModel Choice { get; }
}
