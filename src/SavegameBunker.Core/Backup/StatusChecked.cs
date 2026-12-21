using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Backup;

/// <summary>
/// The result of one game's status check as the operation queue's observer receives it (PA-12, APP-01).
/// </summary>
/// <remarks>
/// The observer is the one road into row state, and it only hears <see cref="GameOutcome"/> values, so a sweep
/// result needs a case of its own. <see cref="StatusReport"/> cannot be that case: it is a record, and a record
/// cannot derive from the class <see cref="GameOutcome"/> (CS8864). This type carries the report instead and
/// adds nothing to it; like every outcome case it is sealed and built only by its factory, and it holds no text.
/// </remarks>
public sealed class StatusChecked : GameOutcome
{
    private StatusChecked(StatusReport report) => Report = report;

    /// <summary>What <see cref="StatusEngine.CheckAsync"/> returned for the game.</summary>
    public StatusReport Report { get; }

    /// <summary>Wraps <paramref name="report"/> for delivery through <c>OperationContext.ReportGameCompleted</c>.</summary>
    /// <param name="report">The report of one finished status check.</param>
    public static StatusChecked Of(StatusReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return new StatusChecked(report);
    }
}
