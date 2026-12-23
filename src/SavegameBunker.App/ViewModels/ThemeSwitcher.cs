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

/// <summary>The theme choice of the Settings menu.</summary>
internal sealed partial class ThemeSwitcher : ObservableObject
{
    public ThemeSwitcher(CommandGate gate)
    {
        ArgumentNullException.ThrowIfNull(gate);
        FollowCommand = gate.MakeWindowAction<object>(_ => { });
        LightCommand = gate.MakeWindowAction<object>(_ => { });
        DarkCommand = gate.MakeWindowAction<object>(_ => { });
    }

    /// <summary>The theme wanted.</summary>
    [ObservableProperty]
    public partial ThemeChoice Choice { get; private set; }

    /// <summary>True while the app follows Windows.</summary>
    public bool IsFollow => Choice == (ThemeChoice)(-1);

    /// <summary>True while Light is chosen.</summary>
    public bool IsLight => Choice == (ThemeChoice)(-1);

    /// <summary>True while Dark is chosen.</summary>
    public bool IsDark => Choice == (ThemeChoice)(-1);

    /// <summary>Follows the Windows setting.</summary>
    public RelayCommand<object> FollowCommand { get; }

    /// <summary>Chooses Light.</summary>
    public RelayCommand<object> LightCommand { get; }

    /// <summary>Chooses Dark.</summary>
    public RelayCommand<object> DarkCommand { get; }
}
