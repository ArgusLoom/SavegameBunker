using SavegameBunker.Core.IO;

namespace SavegameBunker.Core.Tests.Faults;

/// <summary>
/// Runs one operation under a fault at call 1, 2, 3 and so on until a run completes without
/// triggering, so a test covers a crash after every counted call without knowing how many there are.
/// </summary>
public static class FaultHarness
{
    /// <summary>
    /// For n = 1, 2, ...: builds a wrapper over <paramref name="real"/> with the plan
    /// <paramref name="planFor"/> returns for n, runs the operation, then calls
    /// <paramref name="assertAfter"/>. Stops at the first run in which the plan never fired and returns
    /// n - 1, the number of counted calls the operation makes.
    /// </summary>
    /// <param name="planFor">
    /// Called once per run, before it starts, so it is also where a test prepares a fresh disk state
    /// for run n.
    /// </param>
    /// <param name="runOnce">
    /// The operation. A <see cref="SimulatedCrashException"/> escaping it is the dead process and is
    /// swallowed; any other exception is a test failure.
    /// </param>
    /// <param name="assertAfter">The oracle, called after every run, including the final one that never triggered.</param>
    /// <param name="real">The implementation the wrapper forwards to.</param>
    /// <param name="maxCalls">A guard against an operation that never completes: reaching it fails the run.</param>
    public static async Task<int> ForEachCallIndexAsync(
        Func<int, FaultPlan> planFor,
        Func<FaultInjectingFileOperations, Task> runOnce,
        Func<int, FaultInjectingFileOperations, Task> assertAfter,
        IFileOperations real,
        int maxCalls)
    {
        ArgumentNullException.ThrowIfNull(planFor);
        ArgumentNullException.ThrowIfNull(runOnce);
        ArgumentNullException.ThrowIfNull(assertAfter);
        ArgumentNullException.ThrowIfNull(real);

        for (int n = 1; n <= maxCalls; n++)
        {
            FaultInjectingFileOperations wrapper = new(real, planFor(n));
            try
            {
                await runOnce(wrapper).ConfigureAwait(false);
            }
            catch (SimulatedCrashException)
            {
                // The process died at the fault; what is left on disk is what the oracle inspects.
            }

            await assertAfter(n, wrapper).ConfigureAwait(false);

            if (!wrapper.Triggered)
            {
                return n - 1;
            }
        }

        throw new InvalidOperationException($"The operation still triggered a fault at call {maxCalls}; raise maxCalls or fix the operation.");
    }
}
