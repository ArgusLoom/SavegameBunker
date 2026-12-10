using System.Globalization;

namespace SavegameBunker.Core.Progress;

/// <summary>
/// Identifies one operation so a consumer can ignore progress reports that belong to a previous or
/// another operation (phase 7). The value is opaque; only equality matters.
/// </summary>
/// <param name="Value">The operation's number, unique within one run of the app.</param>
public readonly record struct OperationId(long Value)
{
    /// <summary>The number, for log lines.</summary>
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
