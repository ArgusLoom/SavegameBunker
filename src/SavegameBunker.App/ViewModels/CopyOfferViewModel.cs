namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The content of the copy offer (UI-SPEC section 9, artboard 31): the new folder with its free space and the current folder with
/// what it holds, as two label rows. It holds no wording of its own; the labels and the caption are in the dialog template and the request.
/// </summary>
internal sealed class CopyOfferViewModel
{
    /// <summary>Creates the content.</summary>
    /// <param name="newFolder">The new backup folder as the engine expands it.</param>
    /// <param name="newFacts">Its free space in words, or empty when it is not known.</param>
    /// <param name="currentFolder">The present backup folder as the engine expands it.</param>
    /// <param name="currentFacts">What it holds in words: the backups, the games and their size.</param>
    public CopyOfferViewModel(string newFolder, string newFacts, string currentFolder, string currentFacts)
    {
        ArgumentNullException.ThrowIfNull(newFolder);
        ArgumentNullException.ThrowIfNull(newFacts);
        ArgumentNullException.ThrowIfNull(currentFolder);
        ArgumentNullException.ThrowIfNull(currentFacts);
        NewFolder = newFolder;
        NewFacts = newFacts;
        CurrentFolder = currentFolder;
        CurrentFacts = currentFacts;
    }

    /// <summary>The new backup folder.</summary>
    public string NewFolder { get; }

    /// <summary>The free space of the new folder in words, or empty.</summary>
    public string NewFacts { get; }

    /// <summary>The present backup folder.</summary>
    public string CurrentFolder { get; }

    /// <summary>What the present folder holds in words.</summary>
    public string CurrentFacts { get; }
}
