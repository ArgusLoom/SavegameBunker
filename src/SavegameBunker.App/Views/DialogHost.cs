using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using SavegameBunker.App.ViewModels;
using Wpf.Ui.Controls;

namespace SavegameBunker.App.Views;

/// <summary>
/// The one dialog host of the window (UI-SPEC section 9, O-01): <see cref="IShellDialogs"/> over the one
/// <see cref="ContentDialogHost"/> of the main window and the one template <see cref="ShellDialog"/>.
/// </summary>
/// <remarks>
/// Requests are shown one at a time in the order they came; a request that fails to show does not block the next. The open flag
/// of the <see cref="CommandGate"/> is set on the UI thread before the dialog shows and cleared in every case before the call that
/// showed it completes, so a flow that starts a backup right after <see cref="ShowAsync"/> returned gets it started. Between two
/// queued dialogs the flag is clear for a moment; that is accepted, because the next dialog opens in the same turn of the UI thread.
/// A window that is itself modal (a child window) would not be covered by this flag; no flow of this plan opens one.
/// </remarks>
internal sealed class DialogHost : IShellDialogs
{
    // The gap between the edge of a dialog and what it shows, the same on every side (UI-SPEC section 2).
    private const double Inset = 24;

    // The maximum width of a dialog (560) less the border and the two insets. At 100 percent that leaves 510; at a display scale of
    // 150 percent the one-unit border takes two device pixels and leaves 509.33, so the content is 509 wide at every scale.
    private const double FullContentWidth = 509;

    // The window behind a dialog is dimmed a little more than the library does it (30 percent), so the dialog stands out.
    private static readonly SolidColorBrush Smoke = CreateSmoke();

    private readonly CommandGate _gate;
    private readonly Dispatcher _dispatcher;
    private readonly object _lock = new();
    private ContentDialogHost? _host;
    private Task _tail = Task.CompletedTask;

    /// <summary>Creates the host; <paramref name="dispatcher"/> is the UI thread's, and <paramref name="gate"/> the shell's command gate.</summary>
    public DialogHost(CommandGate gate, Dispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(gate);
        ArgumentNullException.ThrowIfNull(dispatcher);
        _gate = gate;
        _dispatcher = dispatcher;
    }

    /// <summary>Creates the host for the UI thread that calls it.</summary>
    public static DialogHost ForCurrentThread(CommandGate gate) => new(gate, Dispatcher.CurrentDispatcher);

    /// <summary>Gives the host the <see cref="ContentDialogHost"/> of the main window; the window calls it once.</summary>
    public void Attach(ContentDialogHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
    }

    /// <inheritdoc />
    public Task<string> ShowAsync(DialogRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        lock (_lock)
        {
            Task<string> mine = ShowAfterAsync(_tail, request, cancellationToken);

            // The next request waits for this one to end, however it ends; its failure belongs to its own caller.
            _tail = mine.ContinueWith(static _ => { }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            return mine;
        }
    }

    private async Task<string> ShowAfterAsync(Task previous, DialogRequest request, CancellationToken cancellationToken)
    {
        await previous.ConfigureAwait(false);
        if (cancellationToken.IsCancellationRequested)
        {
            return request.DismissId;
        }

        Task<string> shown = await _dispatcher.InvokeAsync(() => ShowOnUiThreadAsync(request, cancellationToken)).Task.ConfigureAwait(false);
        return await shown.ConfigureAwait(false);
    }

    // The library's surface behind the content is square at the bottom, because its footer would follow there. This dialog has no such
    // footer, so the surface is the bottom edge and gets the corners of the dialog (UI-SPEC section 2).
    private static void RoundBottomCorners(DependencyObject parent, ShellDialog view)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, index);
            if (child == view)
            {
                continue;
            }

            if (child is System.Windows.Controls.Border { CornerRadius: { TopLeft: > 0, BottomLeft: 0 } corners } surface)
            {
                surface.CornerRadius = new CornerRadius(corners.TopLeft);
            }

            RoundBottomCorners(child, view);
        }
    }

    private static SolidColorBrush CreateSmoke()
    {
        var brush = new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0));
        brush.Freeze();
        return brush;
    }

    // The library leaves room for a title and a scroll bar this window draws itself, so its gaps are 24 left, 36 right, 42 above and
    // 30 below. Every part between the box and the content gives up its own gap, and the part that lies on the library's surface gets one gap for
    // all sides; on the box itself the gap would show as a frame around that surface. The box is outlined with the stronger of the two
    // border colours.
    private static void FrameContent(ShellDialog view)
    {
        DependencyObject child = view;
        FrameworkElement? onSurface = null;
        bool inBox = true;
        while (VisualTreeHelper.GetParent(child) is { } parent)
        {
            if (parent is Border { Effect: not null } box)
            {
                inBox = false;
                if (onSurface is not null)
                {
                    onSurface.Margin = new Thickness(Inset);
                }

                box.SetResourceReference(Border.BorderBrushProperty, "SavegameBunkerCtlBdBrush");
            }
            else if (parent is Border { Name: "MaskLayer" } mask)
            {
                mask.Background = Smoke;
                return;
            }
            else if (inBox && parent is FrameworkElement part)
            {
                part.Margin = default;

                // The box holds one grid with the surface and, over it, the part that carries the content.
                onSurface = child as FrameworkElement;
                if (part is Control control)
                {
                    control.Padding = default;
                }

                // What stands beside the content in the library's grid is its empty title.
                if (part is Grid)
                {
                    for (int index = 0; index < VisualTreeHelper.GetChildrenCount(part); index++)
                    {
                        if (VisualTreeHelper.GetChild(part, index) is ContentPresenter title && title != child)
                        {
                            title.Visibility = Visibility.Collapsed;
                        }
                    }
                }
            }

            child = parent;
        }
    }

    private async Task<string> ShowOnUiThreadAsync(DialogRequest request, CancellationToken cancellationToken)
    {
        ContentDialogHost host = _host ?? throw new InvalidOperationException("The dialog host is not attached to a window.");
        _gate.SetDialogOpen(true);
        Window? window = Window.GetWindow(host);
        KeyEventHandler? onWindowKeyDown = null;
        try
        {
            string? chosen = null;
            var view = new ShellDialog(request);
            var dialog = new ContentDialog(host)
            {
                Content = view,
                IsFooterVisible = false,
                DialogMaxWidth = 560,
            };

            // Content with fields and lines that come and go would resize the dialog under the player's hands (BHV-UI-264). The library
            // sizes the dialog by its content and ignores DialogWidth here, so the content sets the width.
            if (request.Content is not null)
            {
                view.Width = FullContentWidth;
            }

            // The library scrolls the whole dialog, so a tall one would take its title or its buttons out of view (APP-14). Without that
            // scrolling the dialog gets the height there is, and the template scrolls only what lies between title and buttons.
            ScrollViewer.SetVerticalScrollBarVisibility(dialog, ScrollBarVisibility.Disabled);

            dialog.Loaded += (_, _) =>
            {
                RoundBottomCorners(dialog, view);
                FrameContent(view);
            };

            view.Chosen += id =>
            {
                chosen ??= id;
                dialog.Hide();
            };

            // A click on a free spot takes the focus out of the content, and then its keys do not reach the content. Esc has to end the
            // dialog from there too (UI-SPEC section 9), so the window listens while the dialog is open.
            onWindowKeyDown = (_, e) =>
            {
                if (e.Key == Key.Escape && !(e.OriginalSource is Visual source && view.IsAncestorOf(source)))
                {
                    e.Handled = true;
                    view.Dismiss();
                }
            };
            if (window is not null)
            {
                window.PreviewKeyDown += onWindowKeyDown;
            }

            using CancellationTokenRegistration registration = cancellationToken.Register(() => _dispatcher.BeginInvoke(() =>
            {
                chosen ??= request.DismissId;
                dialog.Hide();
            }));

            await dialog.ShowAsync(CancellationToken.None).ConfigureAwait(true);
            return chosen ?? request.DismissId;
        }
        finally
        {
            if (window is not null && onWindowKeyDown is not null)
            {
                window.PreviewKeyDown -= onWindowKeyDown;
            }

            _gate.SetDialogOpen(false);
        }
    }
}
