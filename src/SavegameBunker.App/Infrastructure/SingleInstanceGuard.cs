using System.Security.Principal;

namespace SavegameBunker.App.Infrastructure;

/// <summary>
/// Keeps a second copy of the app from running for the same Windows user (CAT-06, OD14, OD25). Two
/// copies would both write the catalog and both run operations on the same save folders, so the
/// second one is turned away instead of being allowed to race the first.
/// </summary>
/// <remarks>
/// The guard is a named mutex in the <c>Global\</c> namespace, keyed by the user's SID: one copy per
/// user across sessions, and two users on one machine never block each other. The handle is the only
/// state, so it lives as long as an open handle exists; a crashed process releases it automatically.
/// </remarks>
internal sealed class SingleInstanceGuard : IDisposable
{
    // A private static root keeps the live guard reachable for the whole process lifetime, so the
    // finalizer of the Mutex wrapper can never close the handle while the caller has dropped its
    // reference. Without it a GC would silently end the protection.
    private static SingleInstanceGuard? _root;

    private readonly Mutex _mutex;

    private SingleInstanceGuard(Mutex mutex) => _mutex = mutex;

    /// <summary>The mutex name for the current user: <c>Global\SavegameBunker.&lt;user SID&gt;</c> (OD25).</summary>
    internal static string MutexNameForCurrentUser()
    {
        // The identity owns a token handle, so it is disposed as soon as the SID has been read.
        using var identity = WindowsIdentity.GetCurrent();
        return @"Global\SavegameBunker." + (identity.User?.Value
            ?? throw new InvalidOperationException("The current Windows identity has no SID."));
    }

    /// <summary>
    /// Takes the guard under <paramref name="name"/>, or returns null when another copy already holds it.
    /// </summary>
    internal static SingleInstanceGuard? TryAcquire(string name) => TryAcquire(name, CreateMutex);

    /// <summary>
    /// The overload a test uses to make the factory fail. An <see cref="UnauthorizedAccessException"/>
    /// means the mutex exists but this process may not open it, which is what an elevated or
    /// other-session owner looks like; that counts as already running (OD25).
    /// </summary>
    internal static SingleInstanceGuard? TryAcquire(string name, Func<string, Mutex?> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        Mutex? mutex;
        try
        {
            mutex = factory(name);
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        if (mutex is null)
        {
            return null;
        }

        var guard = new SingleInstanceGuard(mutex);
        _root = guard;
        return guard;
    }

    /// <summary>
    /// Closes the handle. It never calls <c>ReleaseMutex</c>: the mutex is created with
    /// <c>initiallyOwned: false</c> and never waited on, so this process does not own it and the call
    /// would throw. The named object goes away with its last open handle.
    /// </summary>
    public void Dispose()
    {
        if (ReferenceEquals(_root, this))
        {
            _root = null;
        }

        _mutex.Dispose();
    }

    /// <summary>Creates the named mutex, or returns null (after closing the handle) when it already existed.</summary>
    private static Mutex? CreateMutex(string name)
    {
        var mutex = new Mutex(false, name, out var createdNew);
        if (createdNew)
        {
            return mutex;
        }

        mutex.Dispose();
        return null;
    }
}
