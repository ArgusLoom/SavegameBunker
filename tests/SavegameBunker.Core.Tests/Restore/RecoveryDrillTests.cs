using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>The drill's <c>result.json</c>: what an <c>assess</c> or <c>execute</c> process found.</summary>
public sealed record DrillAnswer(
    string Row,
    string? Silent,
    IReadOnlyList<string> Choices,
    string? PutOldBackFrom,
    bool PreviousSavesAreSafe,
    string Safety,
    string OpenFolderPath,
    string? Outcome);

/// <summary>
/// The recovery drill (RST-11): every step runs in a process of its own over a real directory, started with
/// <c>dotnet exec</c> on <c>SavegameBunker.Drill</c>, and a crash is a real process death: the drill kills itself.
/// A process death is not a power loss; nothing here proves that unflushed data survives.
/// </summary>
public sealed class RecoveryDrillTests : IDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private readonly TempFolder _temp = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => _temp.Dispose();

    private string World => _temp.Combine("world");

    private string SaveFolder => _temp.Combine("world", "saves", "alpha");

    private string JournalsFolder => _temp.Combine("world", "local", "journals");

    // The saves the restore replaces, and the archive's content. They match what the drill's setup writes.
    private static SortedDictionary<string, string?> PreRestore() =>
        new(StringComparer.Ordinal) { ["slot.dat"] = "second", ["added.dat"] = "added", ["nested/deep.dat"] = "deep" };

    private static SortedDictionary<string, string?> ArchiveContent() =>
        new(StringComparer.Ordinal) { ["slot.dat"] = "first", ["nested/deep.dat"] = "deep" };

    private static string DrillAssembly()
    {
        char separator = Path.DirectorySeparatorChar;
        string output = AppContext.BaseDirectory.Replace(
            $"{separator}SavegameBunker.Core.Tests{separator}",
            $"{separator}SavegameBunker.Drill{separator}",
            StringComparison.Ordinal);
        return Path.Combine(output, "SavegameBunker.Drill.dll");
    }

    private static async Task<(int ExitCode, string Error)> RunAsync(params string[] arguments)
    {
        ProcessStartInfo start = new(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add("exec");
        start.ArgumentList.Add(DrillAssembly());
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start) ?? throw new InvalidOperationException("The process did not start.");
        Task<string> output = process.StandardOutput.ReadToEndAsync(Ct);
        Task<string> error = process.StandardError.ReadToEndAsync(Ct);
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        limit.CancelAfter(Timeout);
        try
        {
            await process.WaitForExitAsync(limit.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"The drill did not end within {Timeout}: {string.Join(' ', arguments)}");
        }

        await output;
        return (process.ExitCode, await error);
    }

    private static async Task DrillAsync(params string[] arguments)
    {
        (int exitCode, string error) = await RunAsync(arguments);
        Assert.True(exitCode == 0, $"{string.Join(' ', arguments)} exited {exitCode}: {error}");
    }

    // A crash is the planned kill and nothing else: a drill that fell over for another reason says something else.
    private static async Task CrashAsync(params string[] arguments)
    {
        (int exitCode, string error) = await RunAsync(arguments);
        Assert.NotEqual(0, exitCode);
        Assert.Contains("drill: planned process death", error, StringComparison.Ordinal);
    }

    private async Task CrashedRestoreAsync(string role)
    {
        await DrillAsync("setup", World);
        await CrashAsync("restore-crash", World, role);
    }

    private async Task<DrillAnswer> ReadResultAsync() =>
        JsonSerializer.Deserialize<DrillAnswer>(await File.ReadAllTextAsync(_temp.Combine("world", "result.json"), Ct))!;

    private async Task<DrillAnswer> AssessAsync()
    {
        await DrillAsync("assess", World);
        return await ReadResultAsync();
    }

    private async Task<DrillAnswer> ExecuteAsync(string choice)
    {
        await DrillAsync("execute", World, choice);
        return await ReadResultAsync();
    }

    // This process's own look at the disk, through an engine that has seen nothing of what the drill did.
    private async Task<RecoveryAssessment> LookAsync()
    {
        EngineServices engine = TestEngine.Create(
            new KnownFolderValues(_temp.Root, _temp.Root, _temp.Root, _temp.Root, _temp.Root),
            null,
            new FakeTimeProvider(),
            new AppLocations(_temp.Combine("test-app"), _temp.Combine("world", "local")));
        JournalEntry entry = Assert.Single((await engine.Recovery.ScanAsync(Ct)).Entries);
        return await engine.Recovery.AssessAsync(entry, null, Ct);
    }

    private string[] Siblings() =>
        [.. Directory.EnumerateDirectories(Path.GetDirectoryName(SaveFolder)!)
            .Select(path => Path.GetFileName(path))
            .Where(name => name.Contains(".savegamebunker-restore-", StringComparison.Ordinal))];

    private void AssertSettled(SortedDictionary<string, string?> saves)
    {
        Assert.Equal(saves, RestoreWorld.TreeOf(SaveFolder));
        Assert.Empty(Siblings());
        Assert.Empty(Directory.GetFiles(JournalsFolder));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-120")]
    public async Task A_restore_killed_mid_swap_is_finished_by_a_fresh_process()
    {
        await CrashedRestoreAsync("move-in");

        Assert.Single(Directory.GetFiles(JournalsFolder, "*.json"));
        RecoveryAssessment seen = await LookAsync();
        Assert.Equal(RecoveryRow.MidSwap, seen.Decision.Row);

        DrillAnswer assessed = await AssessAsync();
        Assert.Equal("MidSwap", assessed.Row);
        Assert.Equal(["FinishRestore", "PutOldBack", "KeepFolders"], assessed.Choices);
        Assert.True(assessed.PreviousSavesAreSafe);

        DrillAnswer executed = await ExecuteAsync("FinishRestore");
        Assert.Equal("RecoveryCompleted", executed.Outcome);
        AssertSettled(ArchiveContent());
    }

    private string BackupRoot => _temp.Combine("world", "backups");

    private string Journal() => Assert.Single(Directory.GetFiles(JournalsFolder));

    private static void Halve(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        File.WriteAllBytes(path, bytes[..(bytes.Length / 2)]);
    }

    private string Sibling(string marker) =>
        Assert.Single(Directory.GetDirectories(Path.GetDirectoryName(SaveFolder)!, Path.GetFileName(SaveFolder) + marker + "*"));

    private SortedDictionary<string, SortedDictionary<string, string?>> SiblingTrees() =>
        new(
            Siblings().ToDictionary(name => name, name => RestoreWorld.TreeOf(Path.Combine(Path.GetDirectoryName(SaveFolder)!, name))),
            StringComparer.Ordinal);

    // The roles the mid-swap scenarios do not use: a death right after the publish, and right after the trash rename.
    [Theory]
    [InlineData("publish", "JournalLeft", "DiscardJournal", false)]
    [InlineData("trash", "TrashLeftAfterSwap", "CleanLeftover", true)]
    [Trait("Behavior", "BHV-RESTORE-120")]
    public async Task A_restore_killed_outside_the_swap_is_settled_silently(string role, string row, string silent, bool restored)
    {
        await CrashedRestoreAsync(role);

        DrillAnswer assessed = await AssessAsync();
        Assert.Equal(row, assessed.Row);
        Assert.Equal(silent, assessed.Silent);

        Assert.Equal("RecoveryCompleted", (await ExecuteAsync("silent")).Outcome);
        AssertSettled(restored ? ArchiveContent() : PreRestore());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-124")]
    public async Task A_restore_killed_after_the_move_aside_is_put_back_by_a_fresh_process()
    {
        await CrashedRestoreAsync("aside");

        DrillAnswer assessed = await AssessAsync();
        Assert.Equal("MidSwap", assessed.Row);
        Assert.Equal("OldFolder", assessed.PutOldBackFrom);

        Assert.Equal("RecoveryCompleted", (await ExecuteAsync("PutOldBack")).Outcome);
        AssertSettled(PreRestore());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-125")]
    public async Task A_recovery_killed_after_the_move_in_is_cleaned_up_silently_by_the_next_process()
    {
        await CrashedRestoreAsync("move-in");
        await CrashAsync("recover-crash", World, "FinishRestore", "move-in");

        DrillAnswer assessed = await AssessAsync();
        Assert.Equal("OldLeftAfterSwap", assessed.Row);
        Assert.Equal("Verified", assessed.Safety);
        Assert.Equal("CleanLeftover", assessed.Silent);

        Assert.Equal("RecoveryCompleted", (await ExecuteAsync("silent")).Outcome);
        AssertSettled(ArchiveContent());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-126")]
    public async Task A_torn_journal_is_reported_kept_and_deleted_alone_by_KeepFolders()
    {
        await CrashedRestoreAsync("move-in");
        string journal = Journal();
        Halve(journal);
        byte[] torn = await File.ReadAllBytesAsync(journal, Ct);
        SortedDictionary<string, SortedDictionary<string, string?>> folders = SiblingTrees();
        Assert.Equal(2, folders.Count);

        DrillAnswer assessed = await AssessAsync();
        Assert.Equal("JournalUnreadable", assessed.Row);
        Assert.Equal(["KeepFolders"], assessed.Choices);
        Assert.Equal(JournalsFolder, assessed.OpenFolderPath);
        Assert.Equal(torn, await File.ReadAllBytesAsync(journal, Ct));

        Assert.Equal("RecoveryCompleted", (await ExecuteAsync("KeepFolders")).Outcome);
        Assert.Empty(Directory.GetFiles(JournalsFolder));
        Assert.Equal(folders, SiblingTrees());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-126")]
    public async Task A_torn_unpublished_journal_is_deleted_silently()
    {
        await CrashedRestoreAsync("move-in");
        string tmp = Journal() + ".tmp";
        File.Move(Journal(), tmp);
        Halve(tmp);

        DrillAnswer assessed = await AssessAsync();
        Assert.Equal("JournalNotPublished", assessed.Row);
        Assert.Equal("DeleteUnpublishedJournal", assessed.Silent);

        Assert.Equal("RecoveryCompleted", (await ExecuteAsync("silent")).Outcome);
        Assert.Empty(Directory.GetFiles(JournalsFolder));
        Assert.Equal(2, Siblings().Length);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-126")]
    public async Task A_publish_rename_lost_to_a_power_loss_still_assesses_MidSwap()
    {
        await CrashedRestoreAsync("move-in");
        string journal = Journal();
        File.Move(journal, journal + ".tmp");

        Assert.Equal("MidSwap", (await AssessAsync()).Row);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-127")]
    public async Task A_missing_old_folder_is_put_back_from_the_safety_archive()
    {
        await CrashedRestoreAsync("move-in");
        Directory.Delete(Sibling(RestorePlan.OldMarker), recursive: true);

        DrillAnswer assessed = await AssessAsync();
        Assert.Equal("StagingAlone", assessed.Row);
        Assert.Equal("Verified", assessed.Safety);
        Assert.Equal("SafetyArchive", assessed.PutOldBackFrom);

        Assert.Equal("RecoveryCompleted", (await ExecuteAsync("PutOldBack")).Outcome);
        AssertSettled(PreRestore());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-127")]
    public async Task A_missing_old_folder_without_the_backup_volume_can_only_be_kept()
    {
        await CrashedRestoreAsync("move-in");
        Directory.Delete(Sibling(RestorePlan.OldMarker), recursive: true);
        Directory.Move(BackupRoot, BackupRoot + "-unplugged");

        DrillAnswer assessed = await AssessAsync();
        Assert.Equal("StagingAlone", assessed.Row);
        Assert.Equal("VolumeNotFound", assessed.Safety);
        Assert.Equal(["KeepFolders"], assessed.Choices);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-127")]
    public async Task A_missing_staging_folder_leaves_the_old_folder_to_put_back()
    {
        await CrashedRestoreAsync("move-in");
        Directory.Delete(Sibling(RestorePlan.StagingMarker), recursive: true);

        DrillAnswer assessed = await AssessAsync();
        Assert.Equal("OldOnly", assessed.Row);
        Assert.Equal("OldFolder", assessed.PutOldBackFrom);

        Assert.Equal("RecoveryCompleted", (await ExecuteAsync("PutOldBack")).Outcome);
        AssertSettled(PreRestore());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-128")]
    public async Task An_unplugged_backup_volume_still_offers_the_old_folder_and_claims_no_safety()
    {
        await CrashedRestoreAsync("move-in");
        Directory.Move(BackupRoot, BackupRoot + "-unplugged");

        DrillAnswer assessed = await AssessAsync();
        Assert.Equal("MidSwap", assessed.Row);
        Assert.Equal("VolumeNotFound", assessed.Safety);
        Assert.Contains("PutOldBack", assessed.Choices);
        Assert.False(assessed.PreviousSavesAreSafe);
    }
}
