using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Paths;

namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The content of the Add a game dialog (UI-SPEC section 9, artboard 29): the name, the save folder with its live check, and whether Add
/// game may be pressed. The name has to give an id the list does not hold, because the id names the game's folder under the backup
/// folder (CONT-01).
/// </summary>
internal sealed partial class AddGameViewModel : ObservableObject
{
    // As many as v1 showed; UI-SPEC section 10 allows six to eight.
    private const int MaxSuggestions = 8;

    // Short enough that "folder found" behind the path is still in the row of the popup.
    private const int MaxPathCharacters = 50;

    private readonly HashSet<string> _takenIds;
    private readonly IShellPlatform _platform;
    private readonly Dictionary<string, KnownGamePlace> _places = new(StringComparer.Ordinal);
    private readonly HashSet<string> _found = new(StringComparer.Ordinal);
    private readonly HashSet<string> _listFolders = new(WindowsPathComparer.Instance);
    private KnownGame? _taken;
    private string? _takenId;
    private bool _taking;

    // Whether the game was taken because the typed text was exactly its name, and not by a press of the player.
    private bool _takenByTyping;

    // The text that was exactly the name of the game taken that way.
    private string _typedName = string.Empty;

    // The id the backup folder was last looked at for.
    private string? _lookedUpId;

    // A text of the player's that the folder of the taken game replaces: any text for the PCGamingWiki button, as in v1, and a folder
    // that was refused for a picked suggestion.
    private string? _replaceable;

    /// <summary>Creates the content.</summary>
    /// <param name="takenIds">The ids of the games in the list; they are compared without regard to case.</param>
    /// <param name="choice">The folder field, Browse and the live check.</param>
    /// <param name="platform">Opens the PCGamingWiki search.</param>
    public AddGameViewModel(IEnumerable<string> takenIds, FolderChoiceViewModel choice, IShellPlatform platform)
    {
        ArgumentNullException.ThrowIfNull(takenIds);
        ArgumentNullException.ThrowIfNull(choice);
        ArgumentNullException.ThrowIfNull(platform);
        _platform = platform;
        WikiCommand = new RelayCommand(LookUp, () => !string.IsNullOrWhiteSpace(Name));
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

    /// <summary>That the backup folder already holds backups under the id of this name, worded; null while there are none.</summary>
    [ObservableProperty]
    public partial string? BackupsMessage { get; private set; }

    /// <summary>
    /// Counts the backups that wait under an id and hands the number back on the UI thread. A game that was removed leaves its backups,
    /// and a new game with the same id gets them, so the player is told.
    /// </summary>
    internal Action<string, Action<int>>? CountBackups { get; init; }

    /// <summary>
    /// The PCGamingWiki lookup (BHV-UI-043): a name that is exactly one known game fills the form, any other opens the search for it.
    /// </summary>
    public RelayCommand WikiCommand { get; }

    /// <summary>Why PCGamingWiki did not open, worded; null while there is nothing to say.</summary>
    [ObservableProperty]
    public partial string? WikiMessage { get; private set; }

    /// <summary>The folder field, Browse and the live check of the save folder.</summary>
    public FolderChoiceViewModel Choice { get; }

    /// <summary>Whether Add game may be pressed; the dialog's button follows it.</summary>
    public DialogButtonState AddState { get; }

    /// <summary>The known games that match the typed name, in rank order.</summary>
    public ObservableCollection<SuggestionRow> Suggestions { get; } = [];

    /// <summary>Whether the suggestion list is shown.</summary>
    [ObservableProperty]
    public partial bool IsSuggestionListOpen { get; private set; }

    /// <summary>The row the arrow keys are on, or null.</summary>
    [ObservableProperty]
    public partial SuggestionRow? Highlighted { get; set; }

    /// <summary>How many matches there are when not all are shown; else null.</summary>
    [ObservableProperty]
    public partial string? MoreText { get; private set; }

    /// <summary>The line that says no known game matches; else null.</summary>
    [ObservableProperty]
    public partial string? NoMatchText { get; private set; }

    /// <summary>
    /// The id the new game gets: the id of the known-games table while a taken suggestion stands, so the scan and this dialog never file
    /// one game under two ids, and derived from the name as soon as the name is edited (BHV-UI-038).
    /// </summary>
    public string Id => _takenId ?? GameId.Derive(Name);

    /// <summary>
    /// The folder a taken suggestion put into the field, or null. Only this text may name a folder that does not exist yet (D-03), and
    /// only this text is replaced by the next suggestion. The folder check reads it off the UI thread.
    /// </summary>
    internal string? SuggestedFolder { get; private set; }

    /// <summary>Completed once the answer of the probe of this PC was handed to the UI thread, for a test to wait for.</summary>
    internal Task Probing { get; set; } = Task.CompletedTask;

    /// <summary>
    /// Takes what the probe of this PC found. <paramref name="listFolders"/> are the expanded save folders of the games list, so a
    /// game the list holds under another id is marked too.
    /// </summary>
    public void SetPlaces(IReadOnlyList<KnownGamePlace> places, IReadOnlyCollection<string> listFolders)
    {
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(listFolders);
        foreach (KnownGamePlace place in places)
        {
            _places[place.Game.Id] = place;
            if (place.Exists)
            {
                _found.Add(place.Game.Id);
            }
        }

        _listFolders.UnionWith(listFolders.Select(Path.TrimEndingDirectorySeparator)!);
        if (IsSuggestionListOpen)
        {
            RefreshSuggestions();
        }

        // A suggestion taken before the answer has no folder yet.
        FillFolder();
    }

    /// <summary>
    /// Takes a suggestion: its name, its folder unless the player typed or browsed to one that was not refused, and the id of the table.
    /// A game the list holds cannot be taken.
    /// </summary>
    public void Take(SuggestionRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.CanTake)
        {
            TakeGame(row.Game, Choice.IsRefused ? Choice.Folder : null);
        }
    }

    /// <summary>Moves the highlight by one row, stopping at both ends; from no highlight either direction goes to the first row.</summary>
    public void MoveHighlight(int delta)
    {
        if (Suggestions.Count == 0)
        {
            return;
        }

        int current = Highlighted is null ? -1 : Suggestions.IndexOf(Highlighted);
        Highlighted = Suggestions[Math.Clamp(current + delta, 0, Suggestions.Count - 1)];
    }

    /// <summary>Closes the suggestion list and changes nothing else.</summary>
    public void CloseSuggestions()
    {
        IsSuggestionListOpen = false;
        Highlighted = null;
    }

    partial void OnNameChanged(string value)
    {
        // The line belongs to the name that was looked up.
        WikiMessage = null;
        WikiCommand.NotifyCanExecuteChanged();
        if (!_taking)
        {
            _takenId = null;
            _taken = null;
            DropFolderOfTypedName(value);
            Highlighted = null;
            RefreshSuggestions();
            IsSuggestionListOpen = !string.IsNullOrWhiteSpace(value);

            // A name typed by hand that is exactly one known game counts as taken; the typed text stays as it is.
            if (KnownGamesCatalog.FindExact(value) is { } exact)
            {
                Use(exact);
                _takenByTyping = true;
                _typedName = value.Trim();
            }
        }

        UpdateAddState();
    }

    // "The Witcher" on the way to "The Witcher Fan Remake" fills a folder nobody chose. It goes with the name it came with, unless
    // only a label in brackets is added, as in "Hades (Steam)"; the folder of a suggestion the player took stays when the name is edited.
    private void DropFolderOfTypedName(string name)
    {
        string typed = name.Trim();
        bool isLabelled = typed.StartsWith(_typedName, StringComparison.OrdinalIgnoreCase) && typed[_typedName.Length..].TrimStart() is ['(' or '[', ..];
        if (!_takenByTyping || isLabelled)
        {
            return;
        }

        _takenByTyping = false;
        if (SuggestedFolder is { } folder && Choice.Folder == folder)
        {
            SuggestedFolder = null;
            Choice.Folder = string.Empty;
        }
    }

    private void TakeGame(KnownGame game, string? replaceable = null)
    {
        _taking = true;
        Name = game.DisplayName;
        _taking = false;
        CloseSuggestions();
        Use(game, replaceable);
        UpdateAddState();
    }

    private void LookUp()
    {
        // A game the list holds under another id cannot be taken here either, so the button opens its page.
        if (KnownGamesCatalog.FindExact(Name) is { } exact && !IsFolderInList(PathOf(exact)))
        {
            TakeGame(exact, Choice.Folder);
        }
        else
        {
            WikiMessage = WikiLookup.Open(_platform, Name);
        }
    }

    private void Use(KnownGame game, string? replaceable = null)
    {
        _takenByTyping = false;
        _replaceable = replaceable;
        _takenId = game.Id.Length > 0 ? game.Id : null;
        _taken = game;
        FillFolder();
    }

    // The folder of the taken suggestion goes into an empty field or over the folder of the suggestion before, never over the player's,
    // except over the text that was marked replaceable when the game was taken.
    private void FillFolder()
    {
        bool typed = !string.IsNullOrWhiteSpace(Choice.Folder) && Choice.Folder != SuggestedFolder;
        if (_taken is null || (typed && Choice.Folder != _replaceable))
        {
            return;
        }

        // A folder a game of the list uses is never filled in: that game is in the list under another id (BHV-UI-260). A game whose
        // folder cannot be worked out here does not empty the player's field.
        string? folder = PathOf(_taken);
        if (IsFolderInList(folder))
        {
            folder = null;
        }

        if (folder is null && typed)
        {
            return;
        }

        // Set before the field, because setting the field starts the check that reads it.
        SuggestedFolder = folder;
        Choice.Folder = folder ?? string.Empty;
    }

    private string? PathOf(KnownGame game) => _places.GetValueOrDefault(game.Id)?.ResolvedPath;

    private bool IsFolderInList(string? path) => path is not null && _listFolders.Contains(Path.TrimEndingDirectorySeparator(path));

    private void RefreshSuggestions()
    {
        string? highlighted = Highlighted?.Game.Id;
        RankedGames ranked = KnownGamesRanking.Rank(KnownGamesCatalog.All, Name, _found, MaxSuggestions);
        Suggestions.Clear();
        foreach (RankedGame match in ranked.Shown)
        {
            Suggestions.Add(Row(match));
        }

        Highlighted = Suggestions.FirstOrDefault(row => row.Game.Id == highlighted);
        MoreText = ranked.Total > ranked.Shown.Count ? ShellViewModel.Format(Strings.AddGame_MoreMatches, ranked.Shown.Count, ranked.Total) : null;
        NoMatchText = ranked.Total == 0 && !string.IsNullOrWhiteSpace(Name) ? Strings.AddGame_NoMatch : null;
    }

    private SuggestionRow Row(RankedGame match)
    {
        KnownGamePlace? place = _places.GetValueOrDefault(match.Game.Id);
        string? path = place?.ResolvedPath;
        return new SuggestionRow(
            match.Game,
            match.Game.DisplayName,
            path is null ? null : ShellViewModel.Format(place!.Exists ? Strings.AddGame_FolderFound : Strings.AddGame_NoFolderYet, StatusBarViewModel.CutAtFront(path, MaxPathCharacters)),
            path,
            match.MatchedAlias is { } alias ? ShellViewModel.Format(Strings.AddGame_AlsoKnownAs, alias) : null,
            _takenIds.Contains(match.Game.Id) || IsFolderInList(path));
    }

    private void UpdateAddState()
    {
        // A blank name derives an empty id, which is not valid; there is nothing to say about it yet.
        string id = Id;
        IdMessage = string.IsNullOrWhiteSpace(Name) ? null
            : !GameId.IsValid(id) ? Strings.AddGame_Unusable
            : _takenIds.Contains(id) ? Strings.AddGame_Similar
            : null;
        AddState.IsEnabled = GameId.IsValid(id) && IdMessage is null && Choice.UseState.IsEnabled;
        if (id == _lookedUpId)
        {
            return;
        }

        _lookedUpId = id;
        BackupsMessage = null;
        if (GameId.IsValid(id) && IdMessage is null)
        {
            CountBackups?.Invoke(id, count =>
            {
                if (id == _lookedUpId)
                {
                    BackupsMessage = count switch
                    {
                        0 => null,
                        1 => Strings.AddGame_BackupsWaiting_One,
                        _ => ShellViewModel.Format(Strings.AddGame_BackupsWaiting_Many, SizeFormat.Count(count, CultureInfo.CurrentCulture)),
                    };
                }
            });
        }
    }
}
