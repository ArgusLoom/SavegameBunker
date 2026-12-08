using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using SavegameBunker.Models;
using SavegameBunker.Services;

namespace SavegameBunker.FixtureGen;

/// <summary>
/// Writes the static fixture corpus once. Takes the output folder as its only argument and refuses
/// to run when that folder already holds anything, because the v1 archives in it can only come from
/// v1 and a second run would silently replace bytes that the hash manifest and the acceptance
/// suite pin. It calls v1's public <see cref="BackupService"/> overloads only, so every archive
/// under <c>archives/v1</c> is what a user's v1 install would have written.
/// </summary>
internal static class Program
{
    private const string GameId = "fixture-game";

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>Pinned so a regenerated crafted archive differs from the committed one only by intent.</summary>
    private static readonly DateTimeOffset CraftedEntryTime = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static int Main(string[] args)
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine("usage: SavegameBunker.FixtureGen <empty-output-folder>");
            return 2;
        }

        var outDir = Path.GetFullPath(args[0]);
        if (Directory.Exists(outDir) && Directory.EnumerateFileSystemEntries(outDir).Any())
        {
            Console.Error.WriteLine($"refusing to run: {outDir} is not empty. The corpus is regenerated only by a deliberate decision.");
            return 1;
        }

        var work = Path.Combine(Path.GetTempPath(), "sb-fixturegen-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(outDir);
            Directory.CreateDirectory(work);

            var v1Names = WriteV1Archives(work, Path.Combine(outDir, "archives", "v1"));
            WriteCraftedArchives(Path.Combine(outDir, "archives", "crafted"));
            WriteCatalogs(Path.Combine(outDir, "catalogs"));
            WriteManifest(outDir);
            WriteReadme(outDir, v1Names);
            Console.WriteLine($"corpus written to {outDir}");
            return 0;
        }
        finally
        {
            try { Directory.Delete(work, recursive: true); } catch (IOException) { }
        }
    }

    // ---- archives written by v1's own BackupService -------------------------------------------

    private static List<(string Fixture, string V1Name)> WriteV1Archives(string work, string v1Dir)
    {
        Directory.CreateDirectory(v1Dir);
        var names = new List<(string, string)>();

        var saveDir = Path.Combine(work, "save");
        Directory.CreateDirectory(Path.Combine(saveDir, "profile"));
        File.WriteAllText(Path.Combine(saveDir, "slot1.sav"), "slot one: level 12, 3 keys\n", Utf8NoBom);
        File.WriteAllText(Path.Combine(saveDir, "profile", "settings.cfg"), "volume=7\nlanguage=en\n", Utf8NoBom);
        var game = new Game { Id = GameId, DisplayName = "Fixture Game", SaveDirTemplate = saveDir.Replace('\\', '/') };
        var service = new BackupService();

        // plain.zip: the bare yyyy-MM-dd_HHmmss.zip name.
        var plain = RunBackup(service, game, Path.Combine(work, "root-plain"), "");
        Place(plain, v1Dir, "plain.zip", names);

        // renamed-by-user.zip: a plain archive under a name v1 never writes.
        File.Copy(plain, Path.Combine(v1Dir, "renamed-by-user.zip"));
        names.Add(("renamed-by-user.zip", "(copy of plain.zip; no v1 name)"));

        // partial.zip: one file held with FileShare.None while v1 walks the folder, so v1 skips it
        // and names the archive -partial.
        string partial;
        using (new FileStream(Path.Combine(saveDir, "slot1.sav"), FileMode.Open, FileAccess.Read, FileShare.None))
            partial = RunBackup(service, game, Path.Combine(work, "root-partial"), "");
        if (!Path.GetFileNameWithoutExtension(partial).EndsWith("-partial", StringComparison.Ordinal))
            throw new InvalidOperationException($"v1 did not name the held-file backup -partial: {partial}");
        Place(partial, v1Dir, "partial.zip", names);

        // pre-restore.zip: the suffix overload restore uses for its safety backup.
        var preRestore = RunBackup(service, game, Path.Combine(work, "root-pre"), "-pre-restore");
        Place(preRestore, v1Dir, "pre-restore.zip", names);

        // collision-a / collision-b: two backups of one game inside one wall-clock second. v1 names
        // the second one <timestamp>-1.zip. Start just after a second boundary so both fit.
        for (var attempt = 0; ; attempt++)
        {
            if (attempt == 10)
                throw new InvalidOperationException("could not produce a same-second collision pair in 10 attempts");
            var root = Path.Combine(work, "root-collision-" + attempt);
            WaitForSecondStart();
            var first = RunBackup(service, game, root, "");
            var second = RunBackup(service, game, root, "");
            if (Path.GetFileNameWithoutExtension(second) != Path.GetFileNameWithoutExtension(first) + "-1")
                continue;
            Place(first, v1Dir, "collision-a.zip", names);
            Place(second, v1Dir, "collision-b.zip", names);
            break;
        }

        return names;
    }

    private static string RunBackup(BackupService service, Game game, string backupRoot, string suffix)
    {
        var result = service.Backup(game, backupRoot, suffix, out var archivePath);
        if (!result.Success || archivePath is null)
            throw new InvalidOperationException($"v1 backup failed: {result.Message}");
        return archivePath;
    }

    private static void Place(string v1Path, string v1Dir, string fixtureName, List<(string, string)> names)
    {
        File.Copy(v1Path, Path.Combine(v1Dir, fixtureName));
        names.Add((fixtureName, Path.GetFileName(v1Path)));
    }

    private static void WaitForSecondStart()
    {
        // Leaves ~700 ms of the current second for two small backups.
        while (DateTime.Now.Millisecond > 250)
            Thread.Sleep(10);
    }

    // ---- archives v1 cannot write on NTFS ------------------------------------------------------

    private static void WriteCraftedArchives(string craftedDir)
    {
        Directory.CreateDirectory(craftedDir);

        WriteZip(Path.Combine(craftedDir, "case-pair.zip"),
            ("Save.dat", "upper-case S: first entry\n"),
            ("save.dat", "lower-case s: second entry\n"));

        // "café.sav" precomposed (U+00E9) and decomposed (e + U+0301). ZipArchive sets the UTF-8
        // name flag for any non-ASCII entry name.
        WriteZip(Path.Combine(craftedDir, "nfc-nfd.zip"),
            ("caf\u00E9.sav", "NFC entry\n"),
            ("cafe\u0301.sav", "NFD entry\n"));

        // Raw entry names, exactly as written: a reserved device name, trailing dot and space, a
        // drive-relative name, a parent-directory traversal and an alternate-data-stream name.
        WriteZip(Path.Combine(craftedDir, "hostile-names.zip"),
            ("CON", "reserved device name\n"),
            ("a.", "trailing dot\n"),
            ("a ", "trailing space\n"),
            ("C:x", "drive-relative\n"),
            ("..\\x", "parent traversal\n"),
            ("a:b", "alternate data stream\n"));

        WriteZip(Path.Combine(craftedDir, "empty.zip"));
    }

    private static void WriteZip(string path, params (string Name, string Content)[] entries)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
        foreach (var (name, content) in entries)
        {
            var entry = zip.CreateEntry(name);
            entry.LastWriteTime = CraftedEntryTime;
            using var writer = entry.Open();
            writer.Write(Utf8NoBom.GetBytes(content));
        }
    }

    // ---- catalogs ------------------------------------------------------------------------------

    private static void WriteCatalogs(string catalogDir)
    {
        Directory.CreateDirectory(catalogDir);

        WriteText(Path.Combine(catalogDir, "comments.json"), """
            // A hand-edited catalog: line comments, block comments and an inline comment.
            {
              /* Relative backupRoot resolves next to this file. */
              "backupRoot": "backups", // inline comment
              "games": [
                {
                  // The id is also the backup sub-folder name.
                  "id": "fixture-game",
                  "displayName": "Fixture Game",
                  "saveDirTemplate": "%DOCUMENTS%/Fixture Game/Saves"
                }
              ]
            }
            """);

        WriteText(Path.Combine(catalogDir, "trailing-commas.json"), """
            {
              "backupRoot": "backups",
              "games": [
                {
                  "id": "fixture-game",
                  "displayName": "Fixture Game",
                  "saveDirTemplate": "%APPDATA%/Fixture Game/Saves",
                },
                {
                  "id": "second-game",
                  "displayName": "Second Game",
                  "saveDirTemplate": "%LOCALAPPDATA%/Second Game",
                },
              ],
            }
            """);

        WriteText(Path.Combine(catalogDir, "forward-slashes.json"), """
            {
              "backupRoot": "D:/Backups/Savegames",
              "games": [
                {
                  "id": "fixture-game",
                  "displayName": "Fixture Game",
                  "saveDirTemplate": "%SAVEDGAMES%/Fixture Game"
                },
                {
                  "id": "second-game",
                  "displayName": "Second Game",
                  "saveDirTemplate": "C:/Games/Second Game/saves"
                }
              ]
            }
            """);

        // Unterminated object: the file ends inside the first game entry.
        WriteText(Path.Combine(catalogDir, "malformed.json"), """
            {
              "backupRoot": "backups",
              "games": [
                {
                  "id": "fixture-game",
                  "displayName": "Fixture Game",
            """);

        WriteText(Path.Combine(catalogDir, "empty-games.json"), """
            {
              "backupRoot": "backups",
              "games": []
            }
            """);
    }

    /// <summary>
    /// UTF-8 without BOM and LF endings whatever the source file's own endings are, because the
    /// bytes are what the manifest pins and a catalog test may compare them.
    /// </summary>
    private static void WriteText(string path, string content) =>
        File.WriteAllBytes(path, Utf8NoBom.GetBytes(content.Replace("\r\n", "\n") + "\n"));

    // ---- manifest and provenance ---------------------------------------------------------------

    private static void WriteManifest(string outDir)
    {
        var lines = Directory.EnumerateFiles(outDir, "*", SearchOption.AllDirectories)
            .Select(file => (Full: file, Rel: Path.GetRelativePath(outDir, file).Replace('\\', '/')))
            .Where(f => f.Rel is not ("fixtures.sha256" or "README.md"))
            .OrderBy(f => f.Rel, StringComparer.Ordinal)
            .Select(f => $"{Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(f.Full)))}  {f.Rel}");
        File.WriteAllBytes(Path.Combine(outDir, "fixtures.sha256"), Utf8NoBom.GetBytes(string.Join("\n", lines) + "\n"));
    }

    private static void WriteReadme(string outDir, List<(string Fixture, string V1Name)> v1Names)
    {
        var sb = new StringBuilder();
        sb.Append("# Fixture corpus\n\n");
        sb.Append("Static test inputs. Do not regenerate: the archives under `archives/v1` were written by v1's own\n");
        sb.Append("`BackupService`, and v1 archives cannot be recreated once v1 is gone. Every file here except this\n");
        sb.Append("README and the manifest is listed in `fixtures.sha256`, checked on every test run.\n\n");
        sb.Append("Generated by `tests/SavegameBunker.FixtureGen` (not in the solution, no `InternalsVisibleTo`).\n\n");
        sb.Append("## Provenance\n\n");
        sb.Append($"- Generated: {DateTime.UtcNow:yyyy-MM-dd}\n");
        sb.Append($"- Runtime: {RuntimeInformation.FrameworkDescription}\n\n");
        sb.Append("## Original v1 archive names\n\n");
        sb.Append("| Fixture (`archives/v1`) | Name v1 gave it |\n|---|---|\n");
        foreach (var (fixture, v1Name) in v1Names)
            sb.Append($"| `{fixture}` | {(v1Name.StartsWith('(') ? v1Name : $"`{v1Name}`")} |\n");
        File.WriteAllBytes(Path.Combine(outDir, "README.md"), Utf8NoBom.GetBytes(sb.ToString()));
    }
}
