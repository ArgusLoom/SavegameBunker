using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.Layout;
using SavegameBunker.Core.Tests.Catalog;

namespace SavegameBunker.Core.Tests.Layout;

/// <summary>One collection, no parallelism: its test takes every thread of the pool, which every other test needs.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class BusyThreadPoolGroup
{
    /// <summary>The collection name the busy pool test joins.</summary>
    public const string Name = "BusyThreadPool";
}

/// <summary>
/// The time limit of a resolve is for a disk or a share that does not answer (CAT-04). A process that is busy
/// with other work must not spend it.
/// </summary>
[Collection(BusyThreadPoolGroup.Name)]
public sealed class BusyThreadPoolTests
{
    [Fact]
    [Trait("Behavior", "BHV-LAYOUT-021")]
    public async Task A_busy_thread_pool_does_not_make_a_folder_unknown()
    {
        var clock = new FakeTimeProvider();
        var bounded = new BoundedCanonicalizer(new ScriptedCanonicalizer((path, _) => path), clock, LayoutChecker.ResolveTimeLimit);
        string folder = Path.Combine(Path.GetTempPath(), "save");
        using var release = new ManualResetEventSlim();
        ThreadPool.GetMinThreads(out int minWorkers, out int minPorts);
        ThreadPool.GetMaxThreads(out int maxWorkers, out int maxPorts);
        int workers = Environment.ProcessorCount;
        Task<(string? Path, bool TimedOut)> asked;
        try
        {
            Assert.True(ThreadPool.SetMinThreads(workers, minPorts) && ThreadPool.SetMaxThreads(workers, maxPorts));
            for (int i = 0; i < workers * 4; i++)
            {
                ThreadPool.QueueUserWorkItem(_ => release.Wait(TimeSpan.FromSeconds(30)));
            }

            asked = bounded.ResolveAsync(folder, TestContext.Current.CancellationToken);

            // Real time, so that an answer that needs no pool thread is there before the clock passes the limit.
            SpinWait.SpinUntil(() => asked.IsCompleted, TimeSpan.FromSeconds(5));
            clock.Advance(LayoutChecker.ResolveTimeLimit * 2);
        }
        finally
        {
            release.Set();
            ThreadPool.SetMaxThreads(maxWorkers, maxPorts);
            ThreadPool.SetMinThreads(minWorkers, minPorts);
        }

        var (resolved, timedOut) = await asked;
        Assert.False(timedOut);
        Assert.Equal(folder, resolved);
    }
}
