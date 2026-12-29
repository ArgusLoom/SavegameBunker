using SavegameBunker.Core.Restore;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// Startup recovery over a journal and the disk (RST-07, RST-09, RST-10). Rows and step sequences are the table in
/// <c>docs/wiki/concepts/recovery-state-table.md</c>. Windows-only rows skip elsewhere with a <c>platform:</c> reason.
/// </summary>
public sealed partial class RestoreRecoveryTests : IDisposable
{
    private readonly RecoveryWorld _world = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _world.Dispose();

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-110")]
    public async Task A_mid_swap_journal_is_scanned_assessed_and_finished_through_EngineServices_Recovery()
    {
        RecoveryScene scene = await _world.MidSwapAsync();
        RestoreRecovery recovery = scene.Engine.Recovery;

        RecoveryScan scan = await recovery.ScanAsync(Ct);
        JournalEntry found = Assert.Single(scan.Entries);
        Assert.Equal(scene.Entry.Path, found.Path);

        RecoveryAssessment assessment = await recovery.AssessAsync(found, null, Ct);

        Assert.Equal(RecoveryRow.MidSwap, assessment.Decision.Row);
        Assert.Equal([RecoveryChoice.FinishRestore, RecoveryChoice.PutOldBack, RecoveryChoice.KeepFolders], assessment.Decision.Choices);
        Assert.Equal(AsideCoverage.Covered, assessment.Facts.Coverage);
        Assert.True(assessment.Decision.PreviousSavesAreSafe);
        Assert.Equal(scene.Plan.DisplayName, assessment.Entry.Plan!.DisplayName);

        RecoveryCompleted completed = Assert.IsType<RecoveryCompleted>(
            await recovery.ExecuteAsync(assessment, RecoveryChoice.FinishRestore, null, Ct));

        Assert.Null(completed.LeftoverPath);
        Assert.Equal(RecoveryWorld.NewFiles["slot.dat"], await File.ReadAllTextAsync(Path.Combine(scene.Plan.Target, "slot.dat"), Ct));
        Assert.Empty(Siblings(scene));
        Assert.Empty(Journals(scene));
    }

    private static string[] Siblings(RecoveryScene scene)
    {
        string? parent = Path.GetDirectoryName(scene.Plan.Target);
        return parent is null
            ? []
            : [.. Directory.EnumerateFileSystemEntries(parent)
                .Select(path => Path.GetFileName(path)!)
                .Where(name => name.Contains(".savegamebunker-restore-", StringComparison.Ordinal))
                .Order(StringComparer.Ordinal)];
    }

    private static string[] Journals(RecoveryScene scene) =>
        Directory.Exists(scene.Engine.Journals.Folder)
            ? [.. Directory.EnumerateFiles(scene.Engine.Journals.Folder).Order(StringComparer.Ordinal)]
            : [];
}
