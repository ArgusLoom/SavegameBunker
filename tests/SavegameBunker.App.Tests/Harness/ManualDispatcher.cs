using SavegameBunker.App.Infrastructure;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>
/// An <see cref="IUiDispatcher"/> that runs nothing until the test says so, so a test can assert that a
/// state change has not reached a view model yet and then drain the work deterministically. It is safe to
/// post from any thread, like the engine's observer calls.
/// </summary>
internal sealed class ManualDispatcher : IUiDispatcher
{
    private readonly Queue<Action> _pending = new();
    private readonly object _gate = new();

    /// <summary>How many posted actions have not run yet.</summary>
    public int PendingCount
    {
        get
        {
            lock (_gate)
            {
                return _pending.Count;
            }
        }
    }

    /// <inheritdoc />
    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        lock (_gate)
        {
            _pending.Enqueue(action);
        }
    }

    /// <summary>Runs the posted actions in the order they were posted, including ones they post, and returns how many ran.</summary>
    public int RunPending()
    {
        int ran = 0;
        while (true)
        {
            Action action;
            lock (_gate)
            {
                if (!_pending.TryDequeue(out Action? next))
                {
                    return ran;
                }

                action = next;
            }

            action();
            ran++;
        }
    }
}
