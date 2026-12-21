namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// The one way a view model reaches the UI thread (APP-01, APP-02). It is the single seam over
/// <c>System.Windows.Threading</c>: view models never see a <c>Dispatcher</c>, and a test replaces it
/// with a dispatcher that runs the queued work on demand.
/// </summary>
/// <remarks>
/// The hop never blocks the caller. The queue's observer calls come from engine threads, one at a time,
/// and a blocking hop would hold the engine until the UI thread answered (wiki: ui-progress-on-the-thread-pool).
/// Work posted from one thread runs in the order it was posted.
/// </remarks>
internal interface IUiDispatcher
{
    /// <summary>Queues <paramref name="action"/> to run on the UI thread and returns at once.</summary>
    void Post(Action action);
}
