using CommunityToolkit.Mvvm.ComponentModel;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Domain;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The content of the Add a game dialog (UI-SPEC section 9, artboard 29): the name, the save folder with its live check, and whether Add
/// game may be pressed. The name has to give an id the list does not hold, because the id names the game's folder under the backup
/// folder (CONT-01).
/// </summary>
internal sealed partial class AddGameViewModel : ObservableObject
{
    private readonly HashSet<string> _takenIds;

    /// <summary>Creates the content.</summary>
    /// <param name="takenIds">The ids of the games in the list; they are compared without regard to case.</param>
    /// <param name="choice">The folder field, Browse and the live check.</param>
    public AddGameViewModel(IEnumerable<string> takenIds, FolderChoiceViewModel choice)
    {
        ArgumentNullException.ThrowIfNull(takenIds);
        ArgumentNullException.ThrowIfNull(choice);
        _takenIds = new HashSet<string>(takenIds, StringComparer.OrdinalIgnoreCase);
        Choice = choice;
        AddState = new DialogButtonState { IsEnabled = false };
        choice.UseState.PropertyChanged += (_, _) => UpdateAddState();
    }

    /// <summary>The typed name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    /// <summary>Why the name cannot be used, worded; null while there is nothing to say.</summary>
    [ObservableProperty]
    public partial string? IdMessage { get; private set; }

    /// <summary>The folder field, Browse and the live check of the save folder.</summary>
    public FolderChoiceViewModel Choice { get; }

    /// <summary>Whether Add game may be pressed; the dialog's button follows it.</summary>
    public DialogButtonState AddState { get; }

    partial void OnNameChanged(string value) => UpdateAddState();

    private void UpdateAddState()
    {
        // A blank name derives an empty id, which is not valid; there is nothing to say about it yet.
        string id = GameId.Derive(Name);
        IdMessage = string.IsNullOrWhiteSpace(Name) ? null
            : !GameId.IsValid(id) ? Strings.AddGame_Unusable
            : _takenIds.Contains(id) ? Strings.AddGame_Similar
            : null;
        AddState.IsEnabled = GameId.IsValid(id) && IdMessage is null && Choice.UseState.IsEnabled;
    }
}
