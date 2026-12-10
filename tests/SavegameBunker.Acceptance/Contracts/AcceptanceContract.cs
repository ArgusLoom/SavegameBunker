using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.Infrastructure;

namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// Base of every contract class. A concrete subclass per engine supplies the driver; the base
/// skips a test on the legacy engine when the test carries a <c>Decision</c> trait, so the tag
/// and the skip cannot drift apart (a decision-changed test asserts the v2 expectation).
/// </summary>
public abstract class AcceptanceContract : IAsyncLifetime
{
    /// <summary>Creates the engine adapter this contract runs against.</summary>
    protected abstract IEngineDriver CreateDriver();

    /// <summary>True for the v1 subclass, whose behaviour decision-tagged tests do not assert.</summary>
    protected abstract bool IsLegacy { get; }

    public ValueTask InitializeAsync()
    {
        var traits = TestContext.Current.TestCase?.Traits;
        if (IsLegacy && traits is not null && traits.TryGetValue("Decision", out var ids) && ids.Count > 0)
        {
            Assert.Skip(DecisionSkipReason.For(ids));
        }

        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }
}
