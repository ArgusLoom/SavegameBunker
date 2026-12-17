using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Views;

/// <summary>The snackbar over <see cref="SnackbarViewModel"/>; it reports the pointer and the keyboard focus, which stop the clock (UI-SPEC section 12.6).</summary>
public sealed partial class SnackbarView : UserControl
{
    /// <summary>Creates the snackbar.</summary>
    public SnackbarView()
    {
        InitializeComponent();
        SnackbarBorder.MouseEnter += (_, _) => Model?.SetHover(true);
        SnackbarBorder.MouseLeave += (_, _) => Model?.SetHover(false);
        SnackbarBorder.IsKeyboardFocusWithinChanged += (_, e) => Model?.SetFocus((bool)e.NewValue);
    }

    private SnackbarViewModel? Model => DataContext as SnackbarViewModel;
}
