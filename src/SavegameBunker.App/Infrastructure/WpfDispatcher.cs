using System.Windows.Threading;

namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// <see cref="IUiDispatcher"/> over the dispatcher of the thread that created it, the window thread.
/// </summary>
internal sealed class WpfDispatcher : IUiDispatcher
{
    private readonly Dispatcher _dispatcher;

    private WpfDispatcher(Dispatcher dispatcher) => _dispatcher = dispatcher;

    /// <summary>
    /// Creates the hop over the dispatcher of the calling thread. The composition root calls it on the window
    /// thread, so no other file names <c>Dispatcher</c>.
    /// </summary>
    public static WpfDispatcher ForCurrentThread() => new(Dispatcher.CurrentDispatcher);

    /// <inheritdoc />
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _dispatcher.BeginInvoke(action);
    }
}
