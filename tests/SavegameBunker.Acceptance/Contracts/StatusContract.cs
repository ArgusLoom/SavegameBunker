using SavegameBunker.Acceptance.Driver;
using SavegameBunker.Acceptance.Layouts;
using SavegameBunker.Acceptance.World;

namespace SavegameBunker.Acceptance.Contracts;

/// <summary>
/// How a save folder is scanned, how it is compared with the newest backup, and which comparison
/// results make a bulk run back a game up. Asserted through <see cref="IStatusDriver"/> only. The
/// comparison and the bulk rules are pure truth tables, so their tests build in-memory values and
/// touch no filesystem; the scan tests build their save folders inside the test's own
/// <see cref="TestWorld"/>. Wording is not part of the contract: a verdict is a
/// <see cref="ComparisonKind"/>, and a bulk run closes with a <see cref="BulkOutcome"/> shape.
/// </summary>
public abstract class StatusContract : AcceptanceContract
{
    private const string GameId = "test-game";
    private const string DisplayName = "Test Game";

    // ---------------------------------------------------------------------------------------------
    // Comparison: a pure truth table over a save snapshot and a list of archives.
    // ---------------------------------------------------------------------------------------------

    /// <summary>An archive named the way the app names one, so its name kind and its file name agree.</summary>
    private static ArchiveInfo Archive(DateTime takenAt, string fileName = "a.zip") =>
        new(fileName, takenAt, 100, fileName.Contains("-partial", StringComparison.Ordinal)
            ? ArchiveNameKind.Partial
            : ArchiveNameKind.Plain);

    private static SaveSnapshot Found(DateTime? lastModified) => new(SaveKind.Found, 1, 10, lastModified, false);

    private static SaveSnapshot NoSaves() => new(SaveKind.NoSaves, 0, 0, null, false);

    private static SaveSnapshot PathError() => new(SaveKind.PathError, 0, 0, null, false);

    [Fact]
    [Trait("Behavior", "BHV-STATUS-001")]
    [Trait("Slice", "Status")]
    public void Unreachable_backup_folder_returns_BackupFolderNotAvailable_even_with_found_saves_and_backups()
    {
        var driver = CreateDriver();
        var save = new SaveSnapshot(SaveKind.Found, 3, 300, DateTime.Now, false);
        var backups = new[] { Archive(DateTime.Now) };

        var comparison = driver.Compare(save, backupRootReachable: false, backups);

        Assert.Equal(ComparisonKind.BackupFolderNotAvailable, comparison.Kind);
    }
}
