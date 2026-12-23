using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace SavegameBunker.App.ViewModels;

/// <summary>Which theme the player wants for this run (UI-SPEC section 7).</summary>
internal enum ThemeChoice
{
    /// <summary>The Windows light or dark setting, also when it changes while the app runs; every start begins here.</summary>
    FollowWindows,

    /// <summary>Light, whatever Windows is set to.</summary>
    Light,

    /// <summary>Dark, whatever Windows is set to.</summary>
    Dark,
}

/// <summary>
/// The theme choice of the Settings menu (UI-SPEC section 7). It lives for the session only (D-01): it is never read from the settings and
/// never written, so every start follows Windows. It holds the choice alone; the window applies it.
/// </summary>
/// <remarks>The theme starts nothing, so it stays available while an operation runs; an open dialog refuses it like every menu command (O-01).</remarks>
internal sealed partial class ThemeSwitcher : ObservableObject
{
    public ThemeSwitcher(CommandGate gate)
    {
        ArgumentNullException.ThrowIfNull(gate);
        FollowCommand = gate.MakeWindowAction<object>(_ => Choose(ThemeChoice.FollowWindows), _ => !gate.IsDialogOpen);
        LightCommand = gate.MakeWindowAction<object>(_ => Choose(ThemeChoice.Light), _ => !gate.IsDialogOpen);
        DarkCommand = gate.MakeWindowAction<object>(_ => Choose(ThemeChoice.Dark), _ => !gate.IsDialogOpen);
    }

    /// <summary>The theme wanted. It changes only when another one is chosen.</summary>
    [ObservableProperty]
    public partial ThemeChoice Choice { get; private set; }

    /// <summary>True while the app follows Windows.</summary>
    public bool IsFollow => Choice == ThemeChoice.FollowWindows;

    /// <summary>True while Light is chosen.</summary>
    public bool IsLight => Choice == ThemeChoice.Light;

    /// <summary>True while Dark is chosen.</summary>
    public bool IsDark => Choice == ThemeChoice.Dark;

    /// <summary>Follows the Windows setting.</summary>
    public RelayCommand<object> FollowCommand { get; }

    /// <summary>Chooses Light.</summary>
    public RelayCommand<object> LightCommand { get; }

    /// <summary>Chooses Dark.</summary>
    public RelayCommand<object> DarkCommand { get; }

    // The flags are raised also when the choice stays: a click on a checkable menu item flips its check first, and the entry that is in
    // place would otherwise end up unchecked.
    private void Choose(ThemeChoice choice)
    {
        Choice = choice;
        OnPropertyChanged(nameof(IsFollow));
        OnPropertyChanged(nameof(IsLight));
        OnPropertyChanged(nameof(IsDark));
    }
}
