using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.V2;
using SavegameBunker.Core.Backup;

namespace SavegameBunker.Acceptance.InfrastructureTests;

/// <summary>
/// The V2 driver's status vocabulary keeps every engine verdict apart. A verdict that collapsed into another
/// (it once did: "not fully checked" read as "changed") lets a regression that returns the wrong one pass
/// every contract that does not also assert the unreadable list.
/// </summary>
public sealed class V2DriverVocabularyTests
{
    public static TheoryData<StatusVerdictKind> Verdicts => [.. Enum.GetValues<StatusVerdictKind>()];

    [Theory]
    [MemberData(nameof(Verdicts))]
    public void Every_status_verdict_maps_to_its_own_driver_kind_and_back(StatusVerdictKind verdict)
    {
        var kind = V2Driver.ToComparisonKind(verdict);

        Assert.Equal(verdict, V2Driver.ToVerdictKind(kind));
    }

    [Fact]
    public void Not_fully_checked_is_its_own_driver_kind_and_needs_a_backup()
    {
        Assert.Equal(ComparisonKind.NotFullyChecked, V2Driver.ToComparisonKind(StatusVerdictKind.NotFullyChecked));
        Assert.NotEqual(ComparisonKind.SavesChangedSinceBackup, ComparisonKind.NotFullyChecked);
        Assert.True(new V2Driver().NeedsBackup(ComparisonKind.NotFullyChecked));
    }
}
