using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using SavegameBunker.App.ViewModels;
using SavegameBunker.Core.Domain;

namespace SavegameBunker.App.Views;

/// <summary>
/// The list column over <see cref="RowListViewModel"/>. The selection lives in the view model (by game id); this class only
/// carries the user's gestures to it and the view model's own changes back to the <see cref="ListView"/>, so a state change that moves a
/// row to another group, which the collection view sees as a removal and an addition, does not end the selection (UI-SPEC section 12.1).
/// </summary>
public sealed partial class GameListView : UserControl
{
    private RowListViewModel? _rows;
    private bool _syncing;
    private bool _gesture;

    /// <summary>Creates the list.</summary>
    public GameListView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;

        // A selection change that the user causes happens inside one of these inputs, or comes from UI Automation with a row it selects.
        GameList.PreviewMouseDown += (_, _) => MarkGesture();
        GameList.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                MarkGesture();
            }
        };
        GameList.PreviewKeyDown += OnPreviewKeyDown;
        GameList.PreviewTextInput += (_, _) => MarkGesture();
        GameList.PreviewMouseRightButtonDown += OnPreviewRightButtonDown;
    }

    // A right-click on a game that is not selected selects it first, so the menu that opens is the menu of the game the pointer
    // is on and the pane follows it (UI-SPEC section 8). A right-click on a selected game keeps a multi-selection as it is.
    private void OnPreviewRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_rows is null || e.OriginalSource is not DependencyObject source)
        {
            return;
        }

        if (ItemsControl.ContainerFromElement(GameList, source) is ListViewItem { DataContext: RowViewModel row } && !_rows.SelectedIds.Contains(row.Id))
        {
            _rows.SelectOnly(row.Id);
        }
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_rows is not null)
        {
            _rows.PropertyChanged -= OnRowsPropertyChanged;
            _rows.BringIntoViewRequested -= OnBringIntoViewRequested;
        }

        _rows = e.NewValue as RowListViewModel;
        ((CollectionViewSource)Resources["RowsView"]).Source = _rows?.Rows;
        if (_rows is null)
        {
            return;
        }

        _rows.PropertyChanged += OnRowsPropertyChanged;
        _rows.BringIntoViewRequested += OnBringIntoViewRequested;
        SyncFromViewModel();
    }

    private void OnRowsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(RowListViewModel.SelectedGameId) or nameof(RowListViewModel.SelectedIds))
        {
            SyncFromViewModel();
        }
    }

    private void OnBringIntoViewRequested(object? sender, GameId id) => ScrollIntoView(id);

    // The list selects while it handles the input, so the mark ends right after it. A longer mark also covers a row that moves to another
    // group just then, for example after Ctrl+B and a small backup, and the selection was lost.
    private void MarkGesture()
    {
        _gesture = true;
        Dispatcher.BeginInvoke(() => _gesture = false, System.Windows.Threading.DispatcherPriority.Send);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        MarkGesture();
        if (e.Key == Key.Escape && _rows is { IsMultiSelect: true })
        {
            // Esc ends a multi-select and keeps the game the pane follows (UI-SPEC section 12.1).
            _rows.EndMultiSelect();
            e.Handled = true;
        }
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || _rows is null)
        {
            return;
        }

        if (!_gesture && e.AddedItems.Count == 0)
        {
            // Not the user: the collection moved or removed a row, which only takes rows out of the selection. The view model's selection
            // stands, so put it back. A row that is added without an input was selected by a screen reader or by voice (BHV-UI-328).
            SyncFromViewModel();
            return;
        }

        // Select all and a Shift range also take the rows of a folded group, which the player does not see; they are left out.
        HashSet<RowViewModel> unseen = [.. e.AddedItems.OfType<RowViewModel>().Where(row => row.IsCollapsed)];
        RowViewModel[] selected = [.. GameList.SelectedItems.OfType<RowViewModel>().Where(row => !unseen.Contains(row))];
        RowViewModel? focused = e.AddedItems.OfType<RowViewModel>().LastOrDefault(row => !unseen.Contains(row)) ?? selected.FirstOrDefault();
        bool extend = (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0;
        _syncing = true;
        try
        {
            _rows.SetSelection([.. selected.Select(row => row.Id)], focused?.Id, extend);
        }
        finally
        {
            _syncing = false;
        }

        if (unseen.Count > 0)
        {
            SyncFromViewModel();
        }
    }

    // Brings the ListView's selection in line with the view model's: the ticked games, or the focused one.
    private void SyncFromViewModel()
    {
        if (_syncing || _rows is null)
        {
            return;
        }

        IReadOnlyList<GameId> ids = _rows.SelectedIds;
        HashSet<RowViewModel> wanted = [.. _rows.Rows.Where(row => ids.Contains(row.Id))];
        if (GameList.SelectedItems.OfType<RowViewModel>().ToHashSet().SetEquals(wanted))
        {
            return;
        }

        _syncing = true;
        try
        {
            GameList.SelectedItems.Clear();
            foreach (RowViewModel row in wanted)
            {
                GameList.SelectedItems.Add(row);
            }
        }
        finally
        {
            _syncing = false;
        }
    }

    private void ScrollIntoView(GameId id)
    {
        if (_rows?.Find(id) is { } row)
        {
            GameList.ScrollIntoView(row);
        }
    }

    private void OnGroupChevronClick(object sender, RoutedEventArgs e)
    {
        if (_rows is not null && ((FrameworkElement)sender).DataContext is GroupSummary group)
        {
            _rows.SetCollapsed(group.Group, !group.IsCollapsed);
        }
    }

    private void OnClearSearchClick(object sender, RoutedEventArgs e)
    {
        if (_rows is not null)
        {
            _rows.SearchText = string.Empty;
        }
    }
}
