using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SavegameBunker.App.Formatting;
using SavegameBunker.App.Properties;
using SavegameBunker.Core.Scan;

namespace SavegameBunker.App.ViewModels;

/// <summary>One game the scan found, with its tick. Its words are fixed when the results are shown.</summary>
internal sealed partial class FindGamesHit : ObservableObject
{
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
        Detail = string.Join(" \u00B7 ", new[] { PlayedText, SizeText, Path }.OfType<string>());
    }

    /// <summary>What the scan found.</summary>
    public ScanHit Hit { get; }

    /// <summary>True while the game is to be added.</summary>
    [ObservableProperty]
    public partial bool IsTicked { get; set; } = true;

    /// <summary>The name of the game.</summary>
    public string Name => Hit.DisplayName;

    /// <summary>When the game was last played, or null when the folder does not tell.</summary>
    public string? PlayedText { get; }

    /// <summary>The size of the save data.</summary>
    public string SizeText { get; }

    /// <summary>The save folder on this PC.</summary>
    public string Path => Hit.ResolvedPath;

    /// <summary>The second line of the row: when it was played, how large it is and where it is.</summary>
    public string Detail { get; }
}

/// <summary>
/// The content of the results dialog (UI-SPEC section 10): every game the scan found, ticked, and the add button that counts the ticks
/// and is off when there is none.
/// </summary>
internal sealed class FindGamesViewModel
{
    /// <summary>Creates the content over what a scan found.</summary>
    public FindGamesViewModel(ScanResult found, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(found);
        Hits = [.. found.Hits.Select(hit => new FindGamesHit(hit, clock))];
        foreach (FindGamesHit hit in Hits)
        {
            hit.PropertyChanged += OnTick;
        }

        CountTicks();
    }

    /// <summary>The rows.</summary>
    public IReadOnlyList<FindGamesHit> Hits { get; }

    /// <summary>How many games the scan found.</summary>
    public string Heading { get; } = string.Empty;

    /// <summary>Ticks every game.</summary>
    public RelayCommand SelectAllCommand { get; } = new(() => { });

    /// <summary>Clears every tick.</summary>
    public RelayCommand SelectNoneCommand { get; } = new(() => { });

    /// <summary>The label of the add button and whether it may be pressed.</summary>
    public DialogButtonState AddState { get; } = new();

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
