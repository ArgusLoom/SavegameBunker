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

    /// <summary>The process is killed while the call's output was only partly on disk.</summary>
    Tear,

    /// <summary>The user cancels right after the call returned; the process stays alive.</summary>
    CancelAfter,

    /// <summary>A side effect runs once right after the call returned; the process stays alive.</summary>
    RunAfter,

    /// <summary>A side effect runs once right before the first uncounted read whose path starts with a prefix.</summary>
    OnRead,
}

/// <summary>
/// Where and how <see cref="FaultInjectingFileOperations"/> fails. Indices count only
/// <see cref="MutatingAttribute"/> calls, starting at 1.
/// </summary>
public sealed class FaultPlan
{
    private FaultPlan(FaultMode mode, int callIndex, CancellationTokenSource? source = null, Action? sideEffect = null, string? pathPrefix = null)
    {
        Mode = mode;
        CallIndex = callIndex;
        Source = source;
        SideEffect = sideEffect;
        PathPrefix = pathPrefix;
    }

    /// <summary>A plan that never fails.</summary>
    public static FaultPlan None { get; } = new(FaultMode.None, 0);

    /// <summary>The fault kind.</summary>
    public FaultMode Mode { get; }

    /// <summary>The 1-based index of the mutating call the fault applies to; 0 for <see cref="None"/>.</summary>
    public int CallIndex { get; }

    /// <summary>The source <see cref="CancelAfter"/> cancels.</summary>
    internal CancellationTokenSource? Source { get; }

    /// <summary>The action <see cref="RunAfter"/> and <see cref="OnRead"/> run once.</summary>
    internal Action? SideEffect { get; }

    /// <summary>The path prefix <see cref="OnRead"/> waits for.</summary>
    internal string? PathPrefix { get; }

    /// <summary>Call <paramref name="callIndex"/> throws an <see cref="IOException"/> instead of reaching the inner implementation.</summary>
    public static FaultPlan FailBefore(int callIndex) => new(FaultMode.FailBefore, callIndex);

    /// <summary>
    /// Call <paramref name="callIndex"/> reaches the inner implementation, then the wrapper is dead: that
    /// call and every later call, reads included, throw <see cref="SimulatedCrashException"/>.
    /// </summary>
    public static FaultPlan CrashAfter(int callIndex) => new(FaultMode.CrashAfter, callIndex);

    /// <summary>
    /// Like <see cref="CrashAfter"/>, but first damages what call <paramref name="callIndex"/> produced: a file
    /// it wrote (WriteNew, WriteDurable, PublishNew and CopyNew targets, the CreateArchive staging file,
    /// AppendLine) is truncated to half its length, and ExtractArchive loses every second file of its
    /// destination in ordinal order. Any other member is not damaged further.
    /// </summary>
    /// <remarks>
    /// Tear is pessimistic stress, not a kill oracle: <c>File.Move</c> without overwrite (PublishNew) is
    /// atomic, so a real kill never leaves a half file at its target. <see cref="CrashAfter"/> is the oracle
    /// for what a killed process leaves (review 02-08); Tear checks that recovery code survives damage a
    /// disk fault or an antivirus scanner could cause.
    /// </remarks>
    public static FaultPlan Tear(int callIndex) => new(FaultMode.Tear, callIndex);

    /// <summary>
    /// Call <paramref name="callIndex"/> reaches the inner implementation, then <paramref name="source"/> is
    /// cancelled and the wrapper stays alive, as a user cancel at a boundary does.
    /// </summary>
    public static FaultPlan CancelAfter(int callIndex, CancellationTokenSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new(FaultMode.CancelAfter, callIndex, source);
    }

    /// <summary>
    /// Call <paramref name="callIndex"/> reaches the inner implementation, then <paramref name="sideEffect"/> runs
    /// once and the wrapper stays alive: later calls still reach the inner implementation.
    /// </summary>
    /// <remarks>
    /// Used to recreate a live folder with a file inside between the move-aside and the move-in (research D5; the
    /// folder is non-empty so the move-in fails on Windows and Linux alike), and by the drill (plan 05-10) to end the
    /// process at a planned index by killing itself.
    /// </remarks>
    public static FaultPlan RunAfter(int callIndex, Action sideEffect)
    {
        ArgumentNullException.ThrowIfNull(sideEffect);
        return new(FaultMode.RunAfter, callIndex, sideEffect: sideEffect);
    }

    /// <summary>
    /// <paramref name="sideEffect"/> runs once, right before the first <see cref="IFileOperations.OpenSharedReadAsync"/>
    /// whose path starts with <paramref name="pathPrefix"/>; that open then proceeds as usual.
    /// </summary>
    /// <remarks>
    /// The read hook for read-only steps that make no counted call, such as the staging verification (the hasher reads
    /// through <c>OpenSharedReadAsync</c>). Plan 05-06 uses it to cancel during verification and to write a file into the
    /// live folder at a chosen read. The prefix is compared ordinal, ignoring case, against the path as the engine passed
    /// it; the paths are the engine's own. A read takes no fault index, so <see cref="CallIndex"/> is 0.
    /// </remarks>
    public static FaultPlan OnRead(string pathPrefix, Action sideEffect)
    {
        ArgumentNullException.ThrowIfNull(pathPrefix);
        ArgumentNullException.ThrowIfNull(sideEffect);
        return new(FaultMode.OnRead, 0, sideEffect: sideEffect, pathPrefix: pathPrefix);
    }

    /// <summary>True when the plan kills the process, so every call past <see cref="CallIndex"/> is dead.</summary>
    internal bool KillsProcess => Mode is FaultMode.CrashAfter or FaultMode.Tear;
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
    private readonly List<string> _opened = [];
    private int _issued;
    private bool _dead;
    private bool _triggered;
    private int _onReadFired;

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
        InvokeAsync(nameof(WriteNewAsync), [path], () => _inner.WriteNewAsync(path, content, cancellationToken), () => TruncateToHalf(path));

    public Task WriteDurableAsync(string path, ReadOnlyMemory<byte> content, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(WriteDurableAsync), [path], () => _inner.WriteDurableAsync(path, content, cancellationToken), () => TruncateToHalf(path));

    public Task ReplaceFileAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(ReplaceFileAsync), [sourcePath, targetPath], () => _inner.ReplaceFileAsync(sourcePath, targetPath, cancellationToken));

    public Task PublishNewAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(PublishNewAsync), [sourcePath, targetPath], () => _inner.PublishNewAsync(sourcePath, targetPath, cancellationToken), () => TruncateToHalf(targetPath));

    public Task MoveDirectoryAsync(string sourcePath, string targetPath, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(MoveDirectoryAsync), [sourcePath, targetPath], () => _inner.MoveDirectoryAsync(sourcePath, targetPath, cancellationToken));

    public Task DeleteFileAsync(string path, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(DeleteFileAsync), [path], () => _inner.DeleteFileAsync(path, cancellationToken));

    public Task DeleteDirectoryAsync(string path, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(DeleteDirectoryAsync), [path], () => _inner.DeleteDirectoryAsync(path, cancellationToken));

    public Task CreateArchiveAsync(string stagingPath, ArchivePayload payload, IProgress<long>? progress, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(CreateArchiveAsync), [stagingPath], () => _inner.CreateArchiveAsync(stagingPath, payload, progress, cancellationToken), () => TruncateToHalf(stagingPath));

    public Task ExtractArchiveAsync(string archivePath, string destinationDirectory, ExtractionPlan plan, IProgress<long>? progress, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(ExtractArchiveAsync), [archivePath, destinationDirectory], () => _inner.ExtractArchiveAsync(archivePath, destinationDirectory, plan, progress, cancellationToken), () => DeleteEverySecondFile(destinationDirectory));

    public Task CopyNewAsync(string sourcePath, string targetPath, IProgress<long>? progress, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(CopyNewAsync), [sourcePath, targetPath], () => _inner.CopyNewAsync(sourcePath, targetPath, progress, cancellationToken), () => TruncateToHalf(targetPath));

    public Task AppendLineAsync(string path, string line, CancellationToken cancellationToken) =>
        InvokeAsync(nameof(AppendLineAsync), [path], () => _inner.AppendLineAsync(path, line, cancellationToken), () => TruncateToHalf(path));

    /// <summary>The paths opened through <see cref="OpenSharedReadAsync"/>, in call order; reads take no fault index.</summary>
    public IReadOnlyList<string> OpenedForRead
    {
        get
        {
            lock (_gate)
            {
                return [.. _opened];
            }
        }
    }

    public async ValueTask<Stream> OpenSharedReadAsync(string path, CancellationToken cancellationToken)
    {
        ThrowIfDead();
        if (_plan.Mode == FaultMode.OnRead
            && path.StartsWith(_plan.PathPrefix!, StringComparison.OrdinalIgnoreCase)
            && Interlocked.CompareExchange(ref _onReadFired, 1, 0) == 0)
        {
            Volatile.Write(ref _triggered, true);
            _plan.SideEffect!();
        }

        lock (_gate)
        {
            _opened.Add(path);
        }

        return await _inner.OpenSharedReadAsync(path, cancellationToken).ConfigureAwait(false);
    }

    private async Task InvokeAsync(string member, string[] paths, Func<Task> forward, Action? tear = null)
    {
        int index = Begin(member, paths);
        await forward().ConfigureAwait(false);
        End(index, tear);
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

    // Applies CrashAfter, Tear, CancelAfter and RunAfter once the inner call has returned.
    private void End(int index, Action? tear)
    {
        if (index != _plan.CallIndex)
        {
            return;
        }

        switch (_plan.Mode)
        {
            case FaultMode.CrashAfter:
                Volatile.Write(ref _triggered, true);
                Volatile.Write(ref _dead, true);
                throw new SimulatedCrashException($"Simulated crash after call {index}.");
            case FaultMode.Tear:
                tear?.Invoke();
                Volatile.Write(ref _triggered, true);
                Volatile.Write(ref _dead, true);
                throw new SimulatedCrashException($"Simulated crash during call {index}: its output is torn.");
            case FaultMode.CancelAfter:
                Volatile.Write(ref _triggered, true);
                _plan.Source!.Cancel();
                break;
            case FaultMode.RunAfter:
                Volatile.Write(ref _triggered, true);
                _plan.SideEffect!();
                break;
            default:
                break;
        }
    }

    private static void TruncateToHalf(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        using FileStream stream = new(path, FileMode.Open, FileAccess.Write, FileShare.None);
        stream.SetLength(stream.Length / 2);
    }

    private static void DeleteEverySecondFile(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        string[] files = [.. Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)];
        for (int i = 1; i < files.Length; i += 2)
        {
            File.Delete(files[i]);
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
