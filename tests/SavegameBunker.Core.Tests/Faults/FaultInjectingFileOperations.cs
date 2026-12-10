using SavegameBunker.Core.IO;

namespace SavegameBunker.Core.Tests.Faults;

/// <summary>What a <see cref="FaultPlan"/> does at its call index.</summary>
public enum FaultMode
{
    /// <summary>No fault.</summary>
    None,

    /// <summary>An ordinary I/O error before the call reaches the disk; the process stays alive.</summary>
    FailBefore,

    /// <summary>The process is killed right after the call returned.</summary>
    CrashAfter,
}

/// <summary>
/// Where and how <see cref="FaultInjectingFileOperations"/> fails. Indices count only
/// <see cref="MutatingAttribute"/> calls, starting at 1.
/// </summary>
public sealed class FaultPlan
{
    private FaultPlan(FaultMode mode, int callIndex)
    {
        Mode = mode;
        CallIndex = callIndex;
    }

    /// <summary>A plan that never fails.</summary>
    public static FaultPlan None { get; } = new(FaultMode.None, 0);

    /// <summary>The fault kind.</summary>
    public FaultMode Mode { get; }

    /// <summary>The 1-based index of the mutating call the fault applies to; 0 for <see cref="None"/>.</summary>
    public int CallIndex { get; }

    /// <summary>Call <paramref name="callIndex"/> throws an <see cref="IOException"/> instead of reaching the inner implementation.</summary>
    public static FaultPlan FailBefore(int callIndex) => new(FaultMode.FailBefore, callIndex);

    /// <summary>
    /// Call <paramref name="callIndex"/> reaches the inner implementation, then the wrapper is dead: that
    /// call and every later call, reads included, throw <see cref="SimulatedCrashException"/>.
    /// </summary>
    public static FaultPlan CrashAfter(int callIndex) => new(FaultMode.CrashAfter, callIndex);

    /// <summary>True when the plan kills the process, so every call past <see cref="CallIndex"/> is dead.</summary>
    internal bool KillsProcess => Mode == FaultMode.CrashAfter;
}

/// <summary>
/// Thrown by every call of a wrapper that has crashed. An operation's own catch-all and rollback run
/// into it, so they cannot touch the disk and the folder stays exactly as a killed process left it.
/// </summary>
public sealed class SimulatedCrashException : Exception
{
    public SimulatedCrashException()
        : base("Simulated crash: the process is dead.")
    {
    }

    public SimulatedCrashException(string message)
        : base(message)
    {
    }

    public SimulatedCrashException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>One counted call: its 1-based index, the member name and the paths it was given.</summary>
public sealed record CallLogEntry(int Index, string Member, IReadOnlyList<string> Paths);

/// <summary>
/// A decorator over <see cref="IFileOperations"/> that numbers every <see cref="MutatingAttribute"/>
/// call and injects one fault at a chosen index (CONT-08, ARCHITECTURE 4.3). After a crash it is dead:
/// every later call throws, so the disk is what a killed process would have left.
/// </summary>
/// <remarks>
/// The member list is kept complete by a reflection test (<c>FileOperationsSeamTests</c>). Calls made
/// after the crash are not logged and take no index. With parallel callers an in-flight call whose
/// index is already past a crash index counts as made after the crash and throws too.
/// </remarks>
public sealed class FaultInjectingFileOperations : IFileOperations
{
    private readonly IFileOperations _inner;
    private readonly FaultPlan _plan;
    private readonly object _gate = new();
    private readonly List<CallLogEntry> _log = [];
    private int _issued;
    private bool _dead;
    private bool _triggered;

    public FaultInjectingFileOperations(IFileOperations inner, FaultPlan plan)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(plan);
        _inner = inner;
        _plan = plan;
    }

    /// <summary>The counted calls in index order.</summary>
    public IReadOnlyList<CallLogEntry> CallLog
    {
        get
        {
            lock (_gate)
            {
                return [.. _log.OrderBy(entry => entry.Index)];
            }
        }
    }

    /// <summary>True once the planned fault has been applied.</summary>
    public bool Triggered => Volatile.Read(ref _triggered);

    /// <summary>The number of counted calls that reached the wrapper while it was alive.</summary>
    public int MutatingCalls
    {
        get
        {
            lock (_gate)
            {
                return _log.Count;
            }
        }
    }

    public Task CreateDirectoryAsync(string path, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(CreateDirectoryAsync), [path], () => _inner.CreateDirectoryAsync(path, cancellationToken));

    public Task WriteNewAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(WriteNewAsync), [path], () => _inner.WriteNewAsync(path, content, cancellationToken));

    public Task WriteDurableAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(WriteDurableAsync), [path], () => _inner.WriteDurableAsync(path, content, cancellationToken));

    public Task ReplaceFileAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(ReplaceFileAsync), [sourcePath, targetPath], () => _inner.ReplaceFileAsync(sourcePath, targetPath, cancellationToken));

    public Task PublishNewAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(PublishNewAsync), [sourcePath, targetPath], () => _inner.PublishNewAsync(sourcePath, targetPath, cancellationToken));

    public Task MoveDirectoryAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(MoveDirectoryAsync), [sourcePath, targetPath], () => _inner.MoveDirectoryAsync(sourcePath, targetPath, cancellationToken));

    public Task DeleteFileAsync(string path, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(DeleteFileAsync), [path], () => _inner.DeleteFileAsync(path, cancellationToken));

    public Task DeleteDirectoryAsync(string path, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(DeleteDirectoryAsync), [path], () => _inner.DeleteDirectoryAsync(path, cancellationToken));

    public Task CreateArchiveAsync(string stagingPath, ArchivePayload payload, IProgress<long>? progress, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(CreateArchiveAsync), [stagingPath], () => _inner.CreateArchiveAsync(stagingPath, payload, progress, cancellationToken));

    public Task ExtractArchiveAsync(string archivePath, string destinationDirectory, ExtractionPlan plan, IProgress<long>? progress, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(ExtractArchiveAsync), [archivePath, destinationDirectory], () => _inner.ExtractArchiveAsync(archivePath, destinationDirectory, plan, progress, cancellationToken));

    public Task CopyNewAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(CopyNewAsync), [sourcePath, targetPath], () => _inner.CopyNewAsync(sourcePath, targetPath, cancellationToken));

    public Task AppendLineAsync(string path, string line, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(AppendLineAsync), [path], () => _inner.AppendLineAsync(path, line, cancellationToken));

    public async ValueTask<Stream> OpenSharedReadAsync(string path, CancellationToken cancellationToken)
    {
        ThrowIfDead();
        return await _inner.OpenSharedReadAsync(path, cancellationToken).ConfigureAwait(false);
    }

    private async Task InvokeAsync(string member, string[] paths, Func<Task> forward)
    {
        int index = Begin(member, paths);
        await forward().ConfigureAwait(false);
        End(index);
    }

    // Takes the next index and applies FailBefore. A call made after the crash throws before it is logged.
    private int Begin(string member, string[] paths)
    {
        ThrowIfDead();
        int index = Interlocked.Increment(ref _issued);
        if (_plan.KillsProcess && index > _plan.CallIndex)
        {
            throw new SimulatedCrashException($"Simulated crash: call {index} ({member}) came after the process died at call {_plan.CallIndex}.");
        }

        lock (_gate)
        {
            _log.Add(new CallLogEntry(index, member, paths));
        }

        if (_plan.Mode == FaultMode.FailBefore && index == _plan.CallIndex)
        {
            Volatile.Write(ref _triggered, true);
            throw new IOException($"Injected failure at call {index}");
        }

        return index;
    }

    // Applies CrashAfter once the inner call has returned.
    private void End(int index)
    {
        if (_plan.Mode == FaultMode.CrashAfter && index == _plan.CallIndex)
        {
            Volatile.Write(ref _triggered, true);
            Volatile.Write(ref _dead, true);
            throw new SimulatedCrashException($"Simulated crash after call {index}.");
        }
    }

    private void ThrowIfDead()
    {
        if (Volatile.Read(ref _dead))
        {
            throw new SimulatedCrashException("Simulated crash: the process is dead, no call reaches the disk.");
        }
    }
}
