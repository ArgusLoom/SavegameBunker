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

    /// <summary>The requests shown, in order.</summary>
    public IReadOnlyList<DialogRequest> Requests => _requests;

    /// <inheritdoc />
    public Task<string> ShowAsync(DialogRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        lock (_requests)
        {
            _requests.Add(request);
        }

        gate?.SetDialogOpen(true);
        try
        {
            return Task.FromResult(Answer?.Invoke(request) ?? request.DefaultId ?? request.DismissId);
        }
        finally
        {
            gate?.SetDialogOpen(false);
        }
    }
}
