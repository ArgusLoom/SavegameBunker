using System.Collections.Concurrent;
using SavegameBunker.App.ViewModels;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>
/// Answers dialog requests from a script and records them, and sets the open flag of the gate around each one exactly as the shipped
/// host does, so a test of a flow sees the same enablement during a question. It shows nothing.
/// </summary>
internal sealed class FakeDialogs(CommandGate? gate = null) : IShellDialogs
{
    private readonly List<DialogRequest> _requests = [];

    /// <summary>Decides the answer; by default the button Enter would press, else the dismissing one.</summary>
    public Func<DialogRequest, string>? Answer { get; set; }

    /// <summary>
    /// Runs while a request is open, before it is answered: a test holds the question there and looks at the window, then lets it go. It
    /// receives the token the flow gave, so a cancel that closes the real dialog closes this one too.
    /// </summary>
    public Func<DialogRequest, CancellationToken, Task>? WhileOpen { get; set; }

    /// <summary>When set, each request adds "dialog:" and its title here, so a test reads the order of the dialogs among the engine's steps.</summary>
    public ConcurrentQueue<string>? Events { get; set; }

    /// <summary>The requests shown, in order.</summary>
    public IReadOnlyList<DialogRequest> Requests
    {
        get
        {
            lock (_requests)
            {
                return [.. _requests];
            }
        }
    }

    /// <inheritdoc />
    public async Task<string> ShowAsync(DialogRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        lock (_requests)
        {
            _requests.Add(request);
        }

        Events?.Enqueue("dialog:" + request.Title);
        gate?.SetDialogOpen(true);
        try
        {
            if (WhileOpen is { } open)
            {
                try
                {
                    await open(request, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return request.DismissId;
                }
            }

            return Answer?.Invoke(request) ?? request.DefaultId ?? request.DismissId;
        }
        finally
        {
            gate?.SetDialogOpen(false);
        }
    }
}
