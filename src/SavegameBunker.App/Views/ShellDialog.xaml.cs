using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Views;

/// <summary>
/// The one dialog template over a <see cref="DialogRequest"/>. It reports the id of the button that ended the dialog through
/// <see cref="Chosen"/> and never closes anything itself; <see cref="DialogHost"/> does that.
/// </summary>
public sealed partial class ShellDialog : UserControl
{
    private readonly DialogRequest _request;

    /// <summary>Creates the dialog for <paramref name="request"/>.</summary>
    internal ShellDialog(DialogRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Buttons);
        _request = request;
        DataContext = request;
        InitializeComponent();
        if (request.Entries is { Count: > 0 } entries)
        {
            DialogEntryList.ItemsSource = entries;
            DialogEntries.Visibility = Visibility.Visible;
        }

        DialogContent.Content = request.Content;

        // A part without anything to show takes its margin with it, so the gaps are the same in every dialog.
        DialogBody.Visibility = request.Body is { Count: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        DialogContent.Visibility = request.Content is null ? Visibility.Collapsed : Visibility.Visible;

        // A list with rows of its own below it takes the room there is and scrolls by itself: no scrolling list in a scrolling dialog.
        if (request.Content is FindGamesViewModel)
        {
            DialogScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;

            // Closer under the title: at 150 percent in the smallest window every unit counts towards a whole row.
            DialogContent.Margin = new Thickness(32, 8, 0, 0);
        }

        // About shows the product's icon and name as its title, in place of the info sign and the title row.
        if (request.Content is AboutViewModel)
        {
            DialogHeader.Visibility = Visibility.Collapsed;

            // The scrolling part starts a little left of the content, so the focus frame of the first link is not cut.
            DialogScroll.Margin = new Thickness(-4, 0, 0, 0);
            DialogContent.Margin = new Thickness(4, 0, 0, 0);

            // The room kept for the line under the links is part of the gap above the button.
            DialogButtons.Margin = new Thickness(0, 8, 0, 0);
        }

        // A command card ends the dialog with the id of its own, as a button does.
        if (request.Content is IDialogChoiceContent choices)
        {
            choices.ChoiceMade += id => Chosen?.Invoke(id);
        }

        if (!string.IsNullOrEmpty(request.Note))
        {
            DialogNote.Text = request.Note;
            if (request.NoteBelowBody)
            {
                // As close as one paragraph to the next: it belongs to the sentence above it.
                DialogNote.Margin = new Thickness(32, 8, 0, 0);
            }
            DialogNote.Visibility = Visibility.Visible;
        }
        PreviewKeyDown += OnPreviewKeyDown;

        // The default button has the focus, so Enter presses it and Esc reaches this control. A dialog that has to scroll opens at the
        // top: a link in its text can take the focus on the way and would leave it scrolled to the end.
        Loaded += (_, _) =>
        {
            FocusDefaultButton();
            DialogScroll.ScrollToTop();
        };
    }

    /// <summary>Raised with the button id when a button that closes the dialog is pressed, or Enter or Esc stands for one.</summary>
    internal event Action<string>? Chosen;

    /// <summary>Ends the dialog as its dismissing button does.</summary>
    internal void Dismiss() => Chosen?.Invoke(_request.DismissId);

    private void OnButtonClick(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not DialogButton button)
        {
            return;
        }

        button.Run?.Invoke();
        if (button.Closes)
        {
            Chosen?.Invoke(button.Id);
        }
    }

    // Esc is the dismissing button. Enter is the default button when the focus is not on a button of its own, which presses itself. A tick box
    // is a button to WPF, but Enter does nothing on it, so there Enter means the default button too.
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // An open suggestion list takes both keys itself: they close it or take a row, and never end the dialog.
        if (e.Key is Key.Escape or Key.Enter && e.OriginalSource is TextBox { DataContext: AddGameViewModel { IsSuggestionListOpen: true } })
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Dismiss();
        }
        else if (e.Key == Key.Enter && e.OriginalSource is CheckBox or not ButtonBase && _request.DefaultId is { } id)
        {
            e.Handled = true;
            DialogButton button = _request.Buttons.First(candidate => candidate.Id == id);

            // A default button that is off (Use this folder before the folder passed its check) is not pressed by Enter either.
            if (button.State is { IsEnabled: false })
            {
                return;
            }

            button.Run?.Invoke();
            if (button.Closes)
            {
                Chosen?.Invoke(id);
            }
        }
    }

    private void FocusDefaultButton()
    {
        string? id = _request.DefaultId;
        if (id is null)
        {
            return;
        }

        Stack<DependencyObject> pending = new();
        pending.Push(DialogButtons);
        while (pending.Count > 0)
        {
            DependencyObject current = pending.Pop();
            if (current is Button { DataContext: DialogButton candidate } button && candidate.Id == id)
            {
                // A default button that is off cannot take the focus: the focus goes to the first field of the content instead.
                if (button.IsEnabled)
                {
                    button.Focus();
                }
                else
                {
                    DialogContent.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                }

                return;
            }

            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(current); i++)
            {
                pending.Push(VisualTreeHelper.GetChild(current, i));
            }
        }
    }
}
