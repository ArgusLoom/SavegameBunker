using System.Runtime.CompilerServices;
using System.Security.Principal;
using SavegameBunker.App.Infrastructure;

namespace SavegameBunker.App.Tests;

/// <summary>
/// The single-instance guard (CAT-06, OD14, OD25). Every test takes a mutex name of its own in the
/// per-session <c>Local\</c> namespace and never the real per-user name, so a running copy of the app
/// is not disturbed.
/// </summary>
public sealed class SingleInstanceGuardTests
{
    private static string UniqueName() => @"Local\SavegameBunker.Tests." + Guid.NewGuid().ToString("N");

    /// <summary>Takes the guard and drops every reference to it, in a frame the JIT cannot keep alive.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AcquireAndForget(string name) => Assert.NotNull(SingleInstanceGuard.TryAcquire(name));

    [Fact]
    [Trait("Behavior", "BHV-INSTANCE-001")]
    public void A_second_acquire_of_a_held_name_returns_null()
    {
        string name = UniqueName();
        using SingleInstanceGuard? first = SingleInstanceGuard.TryAcquire(name);

        Assert.NotNull(first);
        Assert.Null(SingleInstanceGuard.TryAcquire(name));
    }

    [Fact]
    [Trait("Behavior", "BHV-INSTANCE-002")]
    public void After_Dispose_the_name_can_be_acquired_again()
    {
        string name = UniqueName();
        SingleInstanceGuard? first = SingleInstanceGuard.TryAcquire(name);
        Assert.NotNull(first);

        first.Dispose();

        using SingleInstanceGuard? again = SingleInstanceGuard.TryAcquire(name);
        Assert.NotNull(again);
    }

    [Fact]
    [Trait("Behavior", "BHV-INSTANCE-003")]
    public void The_guard_survives_a_garbage_collection_after_the_caller_drops_it()
    {
        string name = UniqueName();
        AcquireAndForget(name);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.Null(SingleInstanceGuard.TryAcquire(name));
    }

    [Fact]
    [Trait("Behavior", "BHV-INSTANCE-004")]
    public void An_access_denied_owner_counts_as_already_running()
    {
        SingleInstanceGuard? guard = SingleInstanceGuard.TryAcquire(
            UniqueName(),
            _ => throw new UnauthorizedAccessException("The mutex belongs to an elevated copy."));

        Assert.Null(guard);
    }

    [Fact]
    [Trait("Behavior", "BHV-INSTANCE-005")]
    public void The_per_user_name_is_the_global_prefix_and_the_current_SID()
    {
        using var identity = WindowsIdentity.GetCurrent();
        string sid = identity.User!.Value;

        Assert.Equal(@"Global\SavegameBunker." + sid, SingleInstanceGuard.MutexNameForCurrentUser());
    }
}
