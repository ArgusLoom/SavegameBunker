namespace SavegameBunker.Core.Progress;

/// <summary>One progress report of one operation.</summary>
/// <param name="Id">The operation the report belongs to; consumers ignore a report whose id is not the current operation's.</param>
/// <param name="Phase">The stage the operation is in.</param>
/// <param name="BytesDone">Bytes processed so far in this phase.</param>
/// <param name="BytesTotal">Bytes to process in this phase; <c>0</c> means the total is unknown.</param>
/// <param name="IsFinal">
/// Set by the producer on the last report of an operation. Nothing infers finality from the byte
/// counts: <c>0/0</c> is an unknown total and <c>n/n</c> can occur mid-phase.
/// </param>
/// <param name="ItemsDone">
/// How many items (archives, for a relocation) are done, or null when the operation does not count items.
/// </param>
/// <param name="ItemsTotal">How many items there are in all, or null when the operation does not count items.</param>
/// <remarks>
/// Throughput is not part of the report: the consumer derives it from successive reports and its own
/// clock, so Core has no UI-driven timing in its contract.
/// </remarks>
public sealed record OperationProgress(OperationId Id, OperationPhase Phase, long BytesDone, long BytesTotal, bool IsFinal, int? ItemsDone = null, int? ItemsTotal = null);
