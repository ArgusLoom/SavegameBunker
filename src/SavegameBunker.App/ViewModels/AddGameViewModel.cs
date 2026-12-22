using CommunityToolkit.Mvvm.ComponentModel;

namespace SavegameBunker.App.ViewModels;

/// <summary>The content of the Add a game dialog. Stub: the flow is not built yet.</summary>
internal sealed partial class AddGameViewModel : ObservableObject
{
    public AddGameViewModel(FolderChoiceViewModel choice) => Choice = choice;

    /// <summary>The typed name.</summary>
    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    /// <summary>The folder field with its live check.</summary>
    public FolderChoiceViewModel Choice { get; }
}
