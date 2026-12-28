using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Views;

/// <summary>
/// The keys, the clicks and the closing of the suggestion list under the name of Add a game. What a suggestion does is decided by
/// <see cref="AddGameViewModel"/>. A popup stays where it opened and on top of everything, so the list closes when the focus leaves
/// the name, when something else is clicked, and when the window or the dialog under it moves (BHV-UI-262).
/// </summary>
public sealed partial class KnownGameNameBox : UserControl
{
    private Window? _window;

    /// <summary>Creates the field.</summary>
    public KnownGameNameBox()
    {
        InitializeComponent();
        AddGameName.PreviewKeyDown += OnNameKeyDown;
        AddGameName.LostKeyboardFocus += (_, _) => Close();
        AddGameSuggestionList.PreviewMouseLeftButtonUp += OnRowClick;
        AddGameSuggestionList.SelectionChanged += (_, _) =>
        {
            if (AddGameSuggestionList.SelectedItem is { } row)
            {
                AddGameSuggestionList.ScrollIntoView(row);
            }
        };
        Loaded += (_, _) => Watch(Window.GetWindow(this));
        Unloaded += (_, _) =>
        {
            Watch(null);
            Close();
        };
    }

    private AddGameViewModel? Model => DataContext as AddGameViewModel;

    private void Close() => Model?.CloseSuggestions();

    private void Watch(Window? window)
    {
        if (_window is not null)
        {
            _window.LocationChanged -= OnWindowChanged;
            _window.SizeChanged -= OnWindowChanged;
            _window.Deactivated -= OnWindowChanged;
            _window.RemoveHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnScrolled));
            _window.RemoveHandler(PreviewMouseDownEvent, new MouseButtonEventHandler(OnMouseDownInWindow));
        }

        _window = window;
        if (_window is not null)
        {
            _window.LocationChanged += OnWindowChanged;
            _window.SizeChanged += OnWindowChanged;
            _window.Deactivated += OnWindowChanged;
            _window.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnScrolled), handledEventsToo: true);
            _window.AddHandler(PreviewMouseDownEvent, new MouseButtonEventHandler(OnMouseDownInWindow), handledEventsToo: true);
        }
    }

    private void OnWindowChanged(object? sender, EventArgs e) => Close();

    // Only a scroll area around the field counts: the list scrolls by itself too.
    private void OnScrolled(object sender, ScrollChangedEventArgs e)
    {
        if (e.VerticalChange != 0 && e.OriginalSource is ScrollViewer viewer && viewer.IsAncestorOf(this))
        {
            Close();
        }
    }

    private void OnMouseDownInWindow(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is Visual source && !IsWithin(source, AddGameName) && !IsWithin(source, (Visual)AddGameSuggestions.Child))
        {
            Close();
        }
    }

    private static bool IsWithin(Visual source, Visual area) => source == area || area.IsAncestorOf(source);

    private void OnNameKeyDown(object sender, KeyEventArgs e)
    {
        if (Model is not { IsSuggestionListOpen: true } model)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Down:
                model.MoveHighlight(1);
                break;
            case Key.Up:
                model.MoveHighlight(-1);
                break;
            case Key.Enter when model.Highlighted is { } row:
                Take(model, row);
                break;
            case Key.Enter or Key.Escape:
                model.CloseSuggestions();
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    private void OnRowClick(object sender, MouseButtonEventArgs e)
    {
        if (Model is { } model
            && ItemsControl.ContainerFromElement(AddGameSuggestionList, (DependencyObject)e.OriginalSource) is ListBoxItem { DataContext: SuggestionRow row })
        {
            Take(model, row);
            e.Handled = true;
        }
    }

    // The new name replaces the typed text, and the player goes on behind it.
    private void Take(AddGameViewModel model, SuggestionRow row)
    {
        model.Take(row);
        if (row.CanTake)
        {
            AddGameName.CaretIndex = AddGameName.Text.Length;
        }
    }
}
