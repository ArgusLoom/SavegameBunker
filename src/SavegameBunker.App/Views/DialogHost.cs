using System.Windows.Controls;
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

    private async Task<string> ShowOnUiThreadAsync(DialogRequest request, CancellationToken cancellationToken)
    {
        ContentDialogHost host = _host ?? throw new InvalidOperationException("The dialog host is not attached to a window.");
        _gate.SetDialogOpen(true);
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

            // The library scrolls the whole dialog, so a tall one would take its title or its buttons out of view (APP-14). Without that
            // scrolling the dialog gets the height there is, and the template scrolls only what lies between title and buttons.
            ScrollViewer.SetVerticalScrollBarVisibility(dialog, ScrollBarVisibility.Disabled);

            view.Chosen += id =>
            {
                chosen ??= id;
                dialog.Hide();
            };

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
            _gate.SetDialogOpen(false);
        }
    }
}
