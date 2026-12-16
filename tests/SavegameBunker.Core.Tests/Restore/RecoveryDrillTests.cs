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
/// <c>dotnet exec</c> on <c>SavegameBunker.Drill</c>, and a crash is a real <see cref="Environment.FailFast(string)"/>.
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

    // A crash is the planned FailFast and nothing else: a drill that fell over for another reason says something else.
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
}
