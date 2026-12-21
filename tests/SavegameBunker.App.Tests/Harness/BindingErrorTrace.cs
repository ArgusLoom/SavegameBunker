using System.Diagnostics;
using System.Windows.Data;

namespace SavegameBunker.App.Tests.Harness;

/// <summary>
/// Collects what WPF writes to its data-binding trace at Warning level: a binding path that does not exist
/// shows an empty field and no exception, so a window test asserts this list is empty (wiki: pitfall of
/// silent bindings, RESEARCH pitfall 7).
/// </summary>
internal sealed class BindingErrorTrace : TraceListener
{
    private readonly object _gate = new();
    private readonly List<string> _errors = [];

    /// <summary>What was traced since the last <see cref="Clear"/>.</summary>
    public IReadOnlyList<string> Errors
    {
        get
        {
            lock (_gate)
            {
                return [.. _errors];
            }
        }
    }

    /// <summary>Forgets what was traced so far.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _errors.Clear();
        }
    }

    /// <summary>Starts listening to the binding trace of this process.</summary>
    public static BindingErrorTrace Attach()
    {
        PresentationTraceSources.Refresh();
        var listener = new BindingErrorTrace();
        PresentationTraceSources.DataBindingSource.Listeners.Add(listener);
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
        return listener;
    }

    /// <inheritdoc />
    public override void Write(string? message)
    {
    }

    /// <inheritdoc />
    public override void WriteLine(string? message)
    {
        if (message is null)
        {
            return;
        }

        lock (_gate)
        {
            _errors.Add(message);
        }
    }
}
