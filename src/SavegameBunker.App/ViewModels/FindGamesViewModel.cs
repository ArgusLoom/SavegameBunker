using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.KnownGames;
using SavegameBunker.Core.Scan;

namespace SavegameBunker.App.ViewModels;

/// <summary>One game the scan found, with its tick. Its words are fixed when the results are shown.</summary>
internal sealed partial class FindGamesHit : ObservableObject
{
    // About as many characters as the second line of a row holds. What the time and the size do not take is left for the folder, which
    // never gets less than the second number.
    private const int LineCharacters = 58;
    private const int LeastPathCharacters = 24;

    /// <summary>Creates the row, ticked.</summary>
    public FindGamesHit(ScanHit hit, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(hit);
        ArgumentNullException.ThrowIfNull(clock);
        Hit = hit;
        CultureInfo culture = CultureInfo.CurrentCulture;
        if (hit.LastPlayedUtc is { } played)
        {
            DateTime local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(played, DateTimeKind.Utc), clock.LocalTimeZone);
            PlayedText = ShellViewModel.Format(Strings.Find_Played, RelativeTimeFormat.Describe(local, clock.GetLocalNow().DateTime, culture));
        }

        SizeText = SizeFormat.Describe(hit.TotalBytes, culture);
        string facts = string.Join(Separator, new[] { PlayedText, SizeText }.OfType<string>()) + Separator;
        Detail = facts + StatusBarViewModel.CutAtFront(Path, Math.Max(LeastPathCharacters, LineCharacters - facts.Length));
    }

    private const string Separator = " \u00B7 ";

    /// <summary>What the scan found.</summary>
    public ScanHit Hit { get; }

    /// <summary>True while the game is to be added.</summary>
    [ObservableProperty]
    public partial bool IsTicked { get; set; } = true;

    /// <summary>The name of the game.</summary>
    public string Name => Hit.DisplayName;

    /// <summary>Two letters of the name for the tile, as the games list has them.</summary>
    public string Monogram => RowViewModel.MonogramOf(Name);

    /// <summary>The hue of the tile, as the games list picks it.</summary>
    public int HueIndex => RowViewModel.HueOf(Name);

    /// <summary>When the game was last played, or null when the folder does not tell.</summary>
    public string? PlayedText { get; }

    /// <summary>The size of the save data.</summary>
    public string SizeText { get; }

    /// <summary>The save folder on this PC.</summary>
    public string Path => Hit.ResolvedPath;

    /// <summary>The second line of the row: when it was played, how large it is and where it is.</summary>
    public string Detail { get; }

    /// <summary>What a screen reader is told of the item (BHV-UI-317).</summary>
    public override string ToString() => Name;
}

/// <summary>
/// The content of the results dialog (UI-SPEC section 10): every game the scan found, ticked, the most recently played first, and the add
/// button that counts the ticks and is off when there is none.
/// </summary>
internal sealed partial class FindGamesViewModel : ObservableObject
{
    /// <summary>Creates the content over what a scan found.</summary>
    public FindGamesViewModel(ScanResult found, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(found);
        // The order of the window: Core delivers by name (BHV-SCAN-003). A game without a time sorts below every time.
        Hits = [.. found.Hits
            .OrderByDescending(hit => hit.LastPlayedUtc)
            .ThenBy(hit => hit.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(hit => hit.GameId, StringComparer.Ordinal)
            .Select(hit => new FindGamesHit(hit, clock))];
        Heading = Hits.Count == 1
            ? Strings.Find_Found_One
            : ShellViewModel.Format(Strings.Find_Found, SizeFormat.Count(Hits.Count, CultureInfo.CurrentCulture));
        SelectAllCommand = new RelayCommand(() => TickAll(true));
        SelectNoneCommand = new RelayCommand(() => TickAll(false));
        if (found.SkippedAlreadyKnown > 0)
        {
            AlreadyText = ShellViewModel.Format(Strings.Find_Already, SizeFormat.Count(found.SkippedAlreadyKnown, CultureInfo.CurrentCulture));
        }

        if (found.SkippedSharedIds.Count > 0)
        {
            // The scan names these by id; the player knows them by the names of the bundled table.
            Dictionary<string, string> names = KnownGamesCatalog.All.ToDictionary(game => game.Id, game => game.DisplayName, StringComparer.Ordinal);
            LeftOut = [.. found.SkippedSharedIds.Select(id => names.GetValueOrDefault(id, id))];
            LeftOutText = ShellViewModel.Format(Strings.Find_LeftOut, SizeFormat.Count(LeftOut.Count, CultureInfo.CurrentCulture));
        }
        foreach (FindGamesHit hit in Hits)
        {
            hit.PropertyChanged += OnTick;
        }

        CountTicks();
    }

    /// <summary>The rows.</summary>
    public IReadOnlyList<FindGamesHit> Hits { get; }

    /// <summary>How many games the scan found.</summary>
    public string Heading { get; }

    /// <summary>How many games were left out because the list holds them, or null when none was. Their names are not told (D-06).</summary>
    public string? AlreadyText { get; }

    /// <summary>The names of the games left out because another game uses the same save folder.</summary>
    public IReadOnlyList<string> LeftOut { get; } = [];

    /// <summary>How many games <see cref="LeftOut"/> names, or null when it is empty.</summary>
    public string? LeftOutText { get; }

    /// <summary>True while the row of the games already in the list is open.</summary>
    [ObservableProperty]
    public partial bool IsAlreadyOpen { get; set; }

    /// <summary>True while the row of the left-out games is open.</summary>
    [ObservableProperty]
    public partial bool IsLeftOutOpen { get; set; }

    /// <summary>Ticks every game.</summary>
    public RelayCommand SelectAllCommand { get; }

    /// <summary>Clears every tick.</summary>
    public RelayCommand SelectNoneCommand { get; }

    /// <summary>The label of the add button and whether it may be pressed.</summary>
    public DialogButtonState AddState { get; } = new();

    // One row is open at a time: in a small window two would leave the list without room.
    partial void OnIsAlreadyOpenChanged(bool value) => IsLeftOutOpen &= !value;

    partial void OnIsLeftOutOpenChanged(bool value) => IsAlreadyOpen &= !value;

    private void TickAll(bool ticked)
    {
        foreach (FindGamesHit hit in Hits)
        {
            hit.IsTicked = ticked;
        }
    }

    private void OnTick(object? sender, PropertyChangedEventArgs e) => CountTicks();

    private void CountTicks()
    {
        int ticked = Hits.Count(hit => hit.IsTicked);
        AddState.IsEnabled = ticked > 0;
        AddState.Text = ticked == 1
            ? Strings.Find_AddOne
            : ShellViewModel.Format(Strings.Find_AddMany, SizeFormat.Count(ticked, CultureInfo.CurrentCulture));
    }
}
