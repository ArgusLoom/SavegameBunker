namespace SavegameBunker.App.ViewModels;

/// <summary>
/// The link between the dialog of a running copy and every other question of the window. The dialog host shows one dialog at a time, so a
/// question asked while the copy dialog is open would wait behind it and the copy dialog would wait for the copy: the window could not be
/// closed. A question asked through <see cref="YieldingDialogs"/> first makes the copy dialog step aside and brings it back after.
/// </summary>
internal sealed class CopyDialogYield
{
    private readonly object _gate = new();
    private Action? _yield;
    private Action? _resume;

    /// <summary>Called by the running copy: how to make its dialog step aside and come back.</summary>
    internal void Register(Action yieldNow, Action resume)
    {
        lock (_gate)
        {
            _yield = yieldNow;
            _resume = resume;
        }
    }

    /// <summary>Called when the copy has ended.</summary>
    internal void Clear()
    {
        lock (_gate)
        {
            _yield = null;
            _resume = null;
        }
    }

    internal void Yield()
    {
        Action? action;
        lock (_gate)
        {
            action = _yield;
        }

        action?.Invoke();
    }

    internal void Resume()
    {
        Action? action;
        lock (_gate)
        {
            action = _resume;
        }

        action?.Invoke();
    }
}

/// <summary>The dialogs the close question is asked through: each question first lets the copy dialog step aside (see <see cref="CopyDialogYield"/>).</summary>
internal sealed class YieldingDialogs(IShellDialogs inner, CopyDialogYield copy) : IShellDialogs
{
    /// <inheritdoc />
    public async Task<string> ShowAsync(DialogRequest request, CancellationToken cancellationToken = default)
    {
        copy.Yield();
        try
        {
            return await inner.ShowAsync(request, cancellationToken).ConfigureAwait(true);
        }
        finally
        {
            copy.Resume();
        }
    }
}
