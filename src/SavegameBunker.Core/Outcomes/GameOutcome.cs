namespace SavegameBunker.Core.Outcomes;

/// <summary>
/// The per-game result an operation reports to the operation queue's observer (plan 02-12): the
/// common base of <c>EnsureBackupResult</c>, <c>RestoreOutcome</c> and <c>RecoveryOutcome</c>.
/// </summary>
/// <remarks>
/// The constructor is <c>private protected</c>, so only types inside Core can derive from it. App,
/// the fake engine of phase 7 and tests therefore cannot invent an outcome case; they receive the
/// cases the real factories build (T-02-32). The base has no members of its own: what a consumer may
/// ask of an outcome is defined by each union's <c>Match</c>.
/// </remarks>
public abstract class GameOutcome
{
    private protected GameOutcome()
    {
    }
}
