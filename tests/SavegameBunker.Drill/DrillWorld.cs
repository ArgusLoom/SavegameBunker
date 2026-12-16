using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Tests;

namespace SavegameBunker.Drill;

/// <summary>What <c>setup</c> and <c>restore-crash</c> record for the processes that come after them.</summary>
/// <param name="Archive">The archive the drill restores.</param>
/// <param name="CrashRole">The role <c>restore-crash</c> died at, so a dry run can repeat the same crash; null before it.</param>
internal sealed record DrillState(string Archive, string? CrashRole);

/// <summary>What <c>assess</c> and <c>execute</c> found, as the test reads it from <c>result.json</c>.</summary>
internal sealed record DrillResult(
    string Row,
    string? Silent,
    IReadOnlyList<string> Choices,
    string? PutOldBackFrom,
    bool PreviousSavesAreSafe,
    string Safety,
    string OpenFolderPath,
    string? Outcome);

/// <summary>
/// The layout of one drill world. Everything the drill writes is below <see cref="Root"/>, including the journals
/// (<c>LocalDataRoot</c> is <c>&lt;root&gt;/local</c>), so no journal reaches the user's profile.
/// </summary>
internal sealed class DrillWorld(string root)
{
    public const string Game = "alpha";

    public string Root { get; } = Path.GetFullPath(root);

    public string CatalogPath => Path.Combine(Root, "catalog", "games.json");

    public string SaveFolder => Path.Combine(Root, "saves", Game);

    public string BackupFolder => Path.Combine(Root, "backups");

    private string StatePath => Path.Combine(Root, "drill.json");

    private string ResultPath => Path.Combine(Root, "result.json");

    /// <summary>The catalog text of this world.</summary>
    public string CatalogText()
    {
        static string Slash(string path) => path.Replace('\\', '/');
        return $$"""
            {
              "backupRoot": "{{Slash(BackupFolder)}}",
              "games": [ { "id": "{{Game}}", "displayName": "{{Game}}", "saveDirTemplate": "{{Slash(SaveFolder)}}" } ]
            }
            """;
    }

    /// <summary>
    /// The engine of this world. <paramref name="hour"/> starts the fake clock, so a later process is later than the
    /// setup. File retries wait on the real clock, because nobody advances a fake one in this process.
    /// </summary>
    public EngineServices Engine(IFileOperations files, int hour) =>
        TestEngine.Create(
            new KnownFolderValues(
                Path.Combine(Root, "docs"),
                Path.Combine(Root, "savedgames"),
                Path.Combine(Root, "appdata"),
                Path.Combine(Root, "localappdata"),
                Path.Combine(Root, "profile")),
            files,
            new FakeTimeProvider(new DateTimeOffset(2026, 12, 11, hour, 0, 0, TimeSpan.Zero)),
            new AppLocations(Path.Combine(Root, "app"), Path.Combine(Root, "local")));

    public void Save(string relative, string content)
    {
        string path = Path.Combine(SaveFolder, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    public DrillState ReadState() => JsonSerializer.Deserialize<DrillState>(File.ReadAllText(StatePath))!;

    public void WriteState(DrillState state) => File.WriteAllText(StatePath, JsonSerializer.Serialize(state));

    public void WriteResult(DrillResult result) => File.WriteAllText(ResultPath, JsonSerializer.Serialize(result));
}
