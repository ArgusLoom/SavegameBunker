using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Restore;
using SavegameBunker.Core.Tests.Backup;
using SavegameBunker.Core.Tests.Faults;

namespace SavegameBunker.Core.Tests.Restore;

/// <summary>
/// A v1 backup that carries the stale list of files of a v2 archive (D-04): v1.0.2 restored a v2 archive, which left
/// <c>.savegamebunker/manifest.json</c> in the save folder, and later backed that folder up. The archives are the ones
/// v1.0.2 itself wrote (<c>Fixtures/v1-over-v2/</c>), each put into the game's archive folder under the name v1 gave it,
/// because the name is part of what the engine reads.
/// </summary>
public sealed class RestoreStaleManifestTests : IDisposable
{
    // The game id the manifests inside the fixtures name.
    private const string Game = "fixture-game";

    private const string FlatName = "2026-12-28_203846.zip";
    private const string TreeName = "2026-12-28_203847.zip";
    private const string ListName = ".savegamebunker/manifest.json";

    // The time of every save a v2 backup of this class holds: well before the backup, whose clock the world fakes.
    private static readonly DateTime SaveWritten = new(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly RestoreWorld _world = new();

    private string SaveFolder => _world.Backup.SaveFolder(Game);

    private string ArchiveFolder => _world.Backup.ArchiveFolder(Game);

    public void Dispose() => _world.Dispose();

    // ------------------------------------------------------------------ recognised: saves changed since (BHV-RESTORE-156)

    [Theory]
    [InlineData("changed-flat.zip", FlatName)]
    [InlineData("changed-tree.zip", TreeName)]
    [Trait("Behavior", "BHV-RESTORE-156")]
    public async Task A_v1_backup_of_changed_saves_is_asked_about_with_the_extra_line_and_restored(string fixture, string v1Name)
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(SaveFolder);
        StoredArchive archive = Place(engine, fixture, v1Name);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        RestorePrompt prompt = Assert.Single(run.Prompts);
        Assert.True(prompt.ArchiveHasStaleManifest);
        Assert.Null(prompt.ArchiveIsComplete);
        RestoreRestored restored = Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Null(restored.ArchiveIsComplete);
        Assert.Equal(SavesOf(archive.FullPath), RestoreWorld.TreeOf(SaveFolder));
        Assert.False(Directory.Exists(Path.Combine(SaveFolder, ".savegamebunker")));
        BackupArchiveRef safety = Assert.IsType<BackupArchiveRef>(restored.SafetyCopy);
        Assert.NotEqual(archive.FullPath, safety.FullPath);
        Assert.Equal(before, SavesOf(safety.FullPath));
        Assert.Null(restored.LeftoverPath);
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-156")]
    public async Task A_stale_archive_is_never_reused_as_the_safety_copy_even_when_the_saves_equal_its_files()
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        File.SetLastWriteTimeUtc(Path.Combine(SaveFolder, "now-only.sav"), SaveWritten);
        StoredArchive first = await _world.BackUpAsync(load, Game);
        // Every live file equals the archive by content and the archive equals its list, so only the stale-list rule can refuse it.
        string stale = BackupWorld.V1BackupOfARewrittenSave(first.FullPath, "now-only.sav");
        File.Delete(first.FullPath);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, _world.ArchiveAt(engine, stale, Game));

        Assert.True(Assert.Single(run.Prompts).ArchiveHasStaleManifest);
        RestoreRestored restored = Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.NotEqual(stale, Assert.IsType<BackupArchiveRef>(restored.SafetyCopy).FullPath);
        Assert.Equal(2, ArchiveNames().Length);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-363")]
    public async Task The_backup_a_restore_came_from_is_still_reused_afterwards()
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        StoredArchive archive = await _world.BackUpAsync(load, Game);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);
        EnsureBackupResult pressed = await BackupWorld.BackupAsync(engine, load, Game, EnsureBackupOptions.ForBackupButton, ct: TestContext.Current.CancellationToken);

        Assert.Equal(archive.FullPath, Assert.IsType<BackupArchiveRef>(Assert.IsType<RestoreRestored>(run.Outcome).SafetyCopy).FullPath);
        Assert.Equal(archive.FullPath, Assert.IsType<EnsureBackupReused>(pressed).Archive.FullPath);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-156")]
    public async Task A_recognised_archive_whose_name_says_partial_also_says_that_files_are_missing()
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        StoredArchive archive = Place(engine, "changed-flat.zip", "2026-12-28_203846-partial.zip");

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        RestorePrompt prompt = Assert.Single(run.Prompts);
        Assert.True(prompt.ArchiveHasStaleManifest);
        Assert.False(prompt.ArchiveIsComplete);
        Assert.False(Assert.IsType<RestoreRestored>(run.Outcome).ArchiveIsComplete);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-156")]
    public async Task Cancel_on_the_question_about_a_stale_archive_writes_nothing()
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(SaveFolder);
        StoredArchive archive = Place(engine, "changed-flat.zip", FlatName);
        string[] beside = Beside();

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive, answer: false);

        Assert.True(Assert.Single(run.Prompts).ArchiveHasStaleManifest);
        Assert.IsType<RestoreDeclined>(run.Outcome);
        Assert.Equal([FlatName], ArchiveNames());
        Assert.False(Directory.Exists(_world.JournalsFolder));
        Assert.Equal(beside, Beside());
        Assert.Equal(before, RestoreWorld.TreeOf(SaveFolder));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Behavior", "BHV-RESTORE-156")]
    public async Task A_v2_archive_and_a_legacy_archive_get_no_extra_line(bool legacy)
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        StoredArchive archive = legacy
            ? Place(engine, Path.Combine("..", "v1", "plain.zip"), "2026-12-08_100341.zip")
            : await _world.BackUpAsync(load, Game);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive, answer: false);

        Assert.False(Assert.Single(run.Prompts).ArchiveHasStaleManifest);
    }

    // ------------------------------------------------------------------ recognised: unchanged saves (BHV-RESTORE-157)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-157")]
    public async Task An_unchanged_v1_backup_that_lost_an_empty_folder_keeps_the_hashes_and_is_restored()
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        StoredArchive archive = Place(engine, "unchanged-empty-folder.zip", TreeName);

        ArchiveInspection inspection = await InspectAsync(archive);
        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        Assert.True(inspection.HasStaleManifest);
        Assert.Empty(inspection.Manifest!.EmptyDirectories);
        Assert.Equal(["slot1.sav"], inspection.Manifest.Files.Select(file => file.Path));
        RestorePrompt prompt = Assert.Single(run.Prompts);
        Assert.True(prompt.ArchiveHasStaleManifest);
        Assert.Null(prompt.ArchiveIsComplete);
        Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Equal(SavesOf(archive.FullPath), RestoreWorld.TreeOf(SaveFolder));
        Assert.False(Directory.Exists(Path.Combine(SaveFolder, "screenshots")));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-157")]
    public async Task An_unchanged_v1_backup_without_empty_folders_matches_its_list_and_gets_no_extra_line()
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        StoredArchive archive = Place(engine, "unchanged.zip", TreeName);

        ArchiveInspection inspection = await InspectAsync(archive);
        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        Assert.False(inspection.HasStaleManifest);
        Assert.NotNull(inspection.Manifest);
        Assert.False(Assert.Single(run.Prompts).ArchiveHasStaleManifest);
        Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Equal(SavesOf(archive.FullPath), RestoreWorld.TreeOf(SaveFolder));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-157")]
    public async Task Other_bytes_of_the_same_length_are_never_restored_from_an_archive_that_only_lost_its_folder_entries()
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        StoredArchive archive = await V2ArchiveAsync(load, engine, ["profile/one.sav", "slots/two.sav"], "shots");
        archive = Rezip(engine, archive, entries =>
        {
            entries.RemoveAll(entry => entry.Name.EndsWith('/'));
            Replace(entries, "profile/one.sav", entries.Single(entry => entry.Name == "profile/one.sav").Time);
        });

        RestoreRun run = await AssertFailsAfterTheQuestionAsync(load, engine, archive, ErrorCode.VerificationFailed);

        Assert.True(run.Prompts[0].ArchiveHasStaleManifest);
    }

    // ------------------------------------------------------------------ refused neighbours (BHV-RESTORE-158)

    [Theory]
    [InlineData("replaced in its place, the name kept")]
    [InlineData("replaced behind the manifest, the file renamed later")]
    [InlineData("manifest first as 7-Zip sorts, the file renamed later")]
    [InlineData("other bytes of the same length, old times")]
    [Trait("Behavior", "BHV-RESTORE-158")]
    public async Task A_v2_archive_in_which_a_save_was_replaced_is_not_recognised_and_fails_verification(string how)
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        StoredArchive archive = await V2ArchiveAsync(load, engine, ["options.cfg", "slot.sav"]);
        archive = how switch
        {
            "replaced in its place, the name kept" => Rezip(engine, archive, entries => Replace(entries, "slot.sav", ListTime(entries).AddDays(1))),
            "replaced behind the manifest, the file renamed later" => Rezip(
                engine,
                archive,
                entries =>
                {
                    Replace(entries, "slot.sav", ListTime(entries).AddDays(1));
                    Entry replaced = entries.Single(entry => entry.Name == "slot.sav");
                    entries.Remove(replaced);
                    entries.Add(replaced);
                },
                LaterName),
            "manifest first as 7-Zip sorts, the file renamed later" => Rezip(
                engine,
                archive,
                entries =>
                {
                    Replace(entries, "slot.sav", ListTime(entries).AddDays(1));
                    entries.Sort((left, right) => string.CompareOrdinal(left.Name, right.Name));
                },
                LaterName),
            _ => Rezip(engine, archive, entries => Replace(entries, "slot.sav", entries.Single(entry => entry.Name == "slot.sav").Time)),
        };

        RestoreRun run = await AssertFailsAfterTheQuestionAsync(load, engine, archive, ErrorCode.VerificationFailed);

        Assert.False(run.Prompts[0].ArchiveHasStaleManifest);
    }

    [Theory]
    [InlineData("a file the zip lacks, old times", ErrorCode.ArchiveCorrupt)]
    [InlineData("a file the list does not name, old times", ErrorCode.ArchiveCorrupt)]
    [InlineData("a folder entry, although a save is newer", ErrorCode.ArchiveCorrupt)]
    [InlineData("a name the app does not give", ErrorCode.ArchiveCorrupt)]
    [InlineData("a v1 backup whose only change is a deleted file", ErrorCode.ArchiveCorrupt)]
    [InlineData("a broken list", ErrorCode.ArchiveManifestInvalid)]
    [InlineData("an unsupported list", ErrorCode.ArchiveManifestInvalid)]
    [Trait("Behavior", "BHV-RESTORE-158")]
    public async Task What_cannot_be_told_to_be_a_v1_backup_is_refused_before_the_question(string shape, ErrorCode expected)
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        StoredArchive archive = shape switch
        {
            "a file the zip lacks, old times" => Rezip(
                engine,
                await V2ArchiveAsync(load, engine, ["options.cfg", "slot.sav"]),
                entries => entries.RemoveAll(entry => entry.Name == "options.cfg")),
            "a file the list does not name, old times" => Rezip(
                engine,
                await V2ArchiveAsync(load, engine, ["options.cfg", "slot.sav"]),
                entries => entries.Insert(0, entries[0] with { Name = "extra.sav" })),
            "a folder entry, although a save is newer" => Rezip(
                engine,
                Place(engine, "changed-tree.zip", TreeName),
                entries => entries.Add(new Entry("screenshots/", [], ListTime(entries)))),
            "a name the app does not give" => Place(engine, "changed-tree.zip", "my-saves.zip"),
            "a v1 backup whose only change is a deleted file" => Rezip(
                engine,
                Place(engine, "unchanged.zip", TreeName),
                entries => entries.RemoveAll(entry => entry.Name == "profile/settings.cfg")),
            "a broken list" => Rezip(engine, Place(engine, "changed-flat.zip", FlatName), entries => RewriteList(entries, _ => "{")),
            _ => Rezip(
                engine,
                Place(engine, "changed-flat.zip", FlatName),
                entries => RewriteList(entries, json => Regex.Replace(json, "\"version\":\\s*1", "\"version\":2"))),
        };

        await AssertRefusedBeforeTheQuestionAsync(load, engine, archive, expected);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-158")]
    public async Task A_stale_list_of_another_game_is_still_refused_as_another_games_archive()
    {
        CatalogLoad load = await _world.Backup.LoadAsync();
        _world.Backup.WriteSave("current.dat", "what the game has now");
        EngineServices engine = _world.Backup.Engine();
        Directory.CreateDirectory(_world.ArchiveFolder);
        string path = Path.Combine(_world.ArchiveFolder, FlatName);
        File.Copy(Fixture("changed-flat.zip"), path);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, _world.ArchiveAt(engine, path));

        Assert.Empty(run.Prompts);
        Assert.Equal(ErrorCode.ArchiveGameMismatch, Assert.IsType<RestoreFailed>(run.Outcome).Error.Code);
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-158")]
    public async Task A_recognised_archive_with_one_damaged_byte_is_never_restored()
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        StoredArchive archive = Place(engine, "changed-flat.zip", FlatName);
        FlipPayloadByte(archive.FullPath, "slot1.sav");
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(SaveFolder);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        Assert.True(Assert.Single(run.Prompts).ArchiveHasStaleManifest);
        Assert.Contains(Assert.IsType<RestoreFailed>(run.Outcome).Error.Code, new[] { ErrorCode.VerificationFailed, ErrorCode.ArchiveCorrupt });
        AssertNothingChanged(before);
    }

    // ------------------------------------------------------------------ the second inspection (BHV-RESTORE-159)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-159")]
    public async Task A_stale_list_seen_only_after_the_safety_copy_ends_the_restore_before_the_journal()
    {
        (CatalogLoad load, _) = await StartAsync();
        StoredArchive archive = Place(_world.Backup.Engine(), "changed-flat.zip", FlatName);
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(SaveFolder);

        // The first open of the archive fails, so the question is asked without knowing what the archive is.
        FaultInjectingFileOperations files = new(
            new PhysicalFileOperations(_world.Backup.Clock),
            FaultPlan.OnRead(archive.FullPath, () => throw new IOException("The archive cannot be read now.")));

        RestoreRun run = await RestoreWorld.RestoreAsync(_world.Backup.Engine(files), load, archive);

        Assert.True(files.Triggered);
        Assert.False(Assert.Single(run.Prompts).ArchiveHasStaleManifest);
        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(ErrorCode.ArchiveUnreadable, failed.Error.Code);
        Assert.NotNull(failed.Error.Detail);
        Assert.False(failed.RecoveryPending);
        Assert.Equal(2, ArchiveNames().Length);
        Assert.Equal(0, run.SwapBegins);
        AssertNothingChanged(before);
    }

    // ------------------------------------------------------------------ what still passes (BHV-RESTORE-162)

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-162")]
    public async Task A_v2_archive_edited_so_that_it_looks_like_a_v1_backup_is_asked_about_and_restored_by_crc()
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        StoredArchive archive = await V2ArchiveAsync(load, engine, ["profile/one.sav", "slots/two.sav"]);
        archive = Rezip(engine, archive, entries => Replace(entries, "profile/one.sav", ListTime(entries).AddDays(1)), LaterName);

        ArchiveInspection inspection = await InspectAsync(archive);
        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        Assert.True(inspection.HasStaleManifest);
        Assert.Null(inspection.Manifest);
        Assert.True(Assert.Single(run.Prompts).ArchiveHasStaleManifest);
        Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Equal(SavesOf(archive.FullPath), RestoreWorld.TreeOf(SaveFolder));
    }

    [Fact]
    [Trait("Behavior", "BHV-RESTORE-162")]
    public async Task A_v2_archive_that_lost_only_its_folder_entries_is_asked_about_and_restored_by_sha_256()
    {
        (CatalogLoad load, EngineServices engine) = await StartAsync();
        StoredArchive archive = await V2ArchiveAsync(load, engine, ["profile/one.sav", "slots/two.sav"], "shots");
        archive = Rezip(engine, archive, entries => entries.RemoveAll(entry => entry.Name.EndsWith('/')));

        ArchiveInspection inspection = await InspectAsync(archive);
        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        Assert.True(inspection.HasStaleManifest);
        Assert.NotNull(inspection.Manifest);
        Assert.True(Assert.Single(run.Prompts).ArchiveHasStaleManifest);
        Assert.IsType<RestoreRestored>(run.Outcome);
        Assert.Equal(SavesOf(archive.FullPath), RestoreWorld.TreeOf(SaveFolder));
    }

    // ------------------------------------------------------------------ helpers

    // One entry of an archive as a test re-zips it; the time holds the wall-clock digits the ZIP stores.
    private sealed record Entry(string Name, byte[] Data, DateTime Time);

    // A real v2 archive of exactly these saves and empty folders, all written long before the backup; then the saves on disk
    // are the player's later ones again, so a restore owes a safety copy.
    private async Task<StoredArchive> V2ArchiveAsync(CatalogLoad load, EngineServices engine, string[] saves, params string[] emptyFolders)
    {
        Directory.Delete(SaveFolder, recursive: true);
        foreach (string save in saves)
        {
            File.SetLastWriteTimeUtc(_world.Backup.WriteSave(save, "archived " + save, Game), SaveWritten);
        }

        foreach (string folder in emptyFolders)
        {
            Directory.CreateDirectory(Path.Combine(SaveFolder, folder));
        }

        StoredArchive archive = await _world.BackUpAsync(load, Game);
        _world.Backup.WriteSave("now-only.sav", "a file the archive lacks", Game);
        return _world.ArchiveAt(engine, archive.FullPath, Game);
    }

    // Writes the archive again with the entries the test changed, in the test's order, and removes the original.
    private StoredArchive Rezip(EngineServices engine, StoredArchive archive, Action<List<Entry>> change, Func<List<Entry>, string>? rename = null)
    {
        List<Entry> entries = [];
        using (ZipArchive source = ZipFile.OpenRead(archive.FullPath))
        {
            foreach (ZipArchiveEntry entry in source.Entries)
            {
                using Stream input = entry.Open();
                using MemoryStream data = new();
                input.CopyTo(data);
                entries.Add(new Entry(entry.FullName, data.ToArray(), entry.LastWriteTime.DateTime));
            }
        }

        change(entries);
        File.Delete(archive.FullPath);
        string path = Path.Combine(ArchiveFolder, rename?.Invoke(entries) ?? archive.FileName);
        using (FileStream stream = File.Create(path))
        using (ZipArchive zip = new(stream, ZipArchiveMode.Create, leaveOpen: false, new UTF8Encoding(false)))
        {
            foreach (Entry entry in entries)
            {
                ZipArchiveEntry written = zip.CreateEntry(entry.Name, CompressionLevel.Optimal);
                written.LastWriteTime = new DateTimeOffset(entry.Time, TimeSpan.Zero);
                if (!entry.Name.EndsWith('/'))
                {
                    using Stream target = written.Open();
                    target.Write(entry.Data);
                }
            }
        }

        return _world.ArchiveAt(engine, path, Game);
    }

    private static DateTime ListTime(List<Entry> entries) => entries.Single(entry => entry.Name == ListName).Time;

    // An app name two days after the list was written, later than any time the tests give a replaced save.
    private static string LaterName(List<Entry> entries) =>
        ArchiveName.ForBackup(new DateTimeOffset(ListTime(entries).AddDays(2), TimeSpan.Zero), ArchiveKind.Complete).FileName;

    // Other bytes of the same length, in the same place, with the given time.
    private static void Replace(List<Entry> entries, string name, DateTime time)
    {
        int at = entries.FindIndex(entry => entry.Name == name);
        entries[at] = new Entry(name, [.. entries[at].Data.Select(value => (byte)(value ^ 1))], time);
    }

    private static void RewriteList(List<Entry> entries, Func<string, string> change)
    {
        int at = entries.FindIndex(entry => entry.Name == ListName);
        entries[at] = entries[at] with { Data = Encoding.UTF8.GetBytes(change(Encoding.UTF8.GetString(entries[at].Data))) };
    }

    // Flips one byte in the middle of the entry's packed data, found through its local header.
    private static void FlipPayloadByte(string archivePath, string entryName)
    {
        byte[] bytes = File.ReadAllBytes(archivePath);
        for (int offset = 0; offset + 30 < bytes.Length; offset++)
        {
            if (bytes[offset] != 0x50 || bytes[offset + 1] != 0x4B || bytes[offset + 2] != 0x03 || bytes[offset + 3] != 0x04)
            {
                continue;
            }

            int nameLength = BitConverter.ToUInt16(bytes, offset + 26);
            int extraLength = BitConverter.ToUInt16(bytes, offset + 28);
            if (Encoding.UTF8.GetString(bytes, offset + 30, nameLength) != entryName)
            {
                continue;
            }

            int packed = (int)BitConverter.ToUInt32(bytes, offset + 18);
            bytes[offset + 30 + nameLength + extraLength + (packed / 2)] ^= 0x01;
            File.WriteAllBytes(archivePath, bytes);
            return;
        }

        Assert.Fail($"The archive has no local entry named {entryName}.");
    }

    private Task<ArchiveInspection> InspectAsync(StoredArchive archive) =>
        new RestoreArchiveInspector(new PhysicalFileOperations(_world.Backup.Clock), _world.Backup.Clock)
            .InspectAsync(archive.FullPath, GameId.Create(Game)!, TestContext.Current.CancellationToken);

    private async Task<RestoreRun> AssertFailsAfterTheQuestionAsync(CatalogLoad load, EngineServices engine, StoredArchive archive, ErrorCode expected)
    {
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(SaveFolder);

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        Assert.Single(run.Prompts);
        RestoreFailed failed = Assert.IsType<RestoreFailed>(run.Outcome);
        Assert.Equal(expected, failed.Error.Code);
        Assert.False(failed.RecoveryPending);
        Assert.Equal(0, run.SwapBegins);
        AssertNothingChanged(before);
        return run;
    }

    private async Task AssertRefusedBeforeTheQuestionAsync(CatalogLoad load, EngineServices engine, StoredArchive archive, ErrorCode expected)
    {
        SortedDictionary<string, string?> before = RestoreWorld.TreeOf(SaveFolder);
        string[] archives = ArchiveNames();

        RestoreRun run = await RestoreWorld.RestoreAsync(engine, load, archive);

        Assert.Empty(run.Prompts);
        Assert.Equal(expected, Assert.IsType<RestoreFailed>(run.Outcome).Error.Code);
        Assert.Equal(archives, ArchiveNames());
        AssertNothingChanged(before);
    }

    private void AssertNothingChanged(SortedDictionary<string, string?> before)
    {
        Assert.Equal(before, RestoreWorld.TreeOf(SaveFolder));
        Assert.Empty(_world.RestoreSiblings());
        Assert.Empty(_world.JournalFiles());
    }

    // The saves on disk before the restore: other bytes under a name the fixtures also hold, and a file they lack.
    private async Task<(CatalogLoad Load, EngineServices Engine)> StartAsync()
    {
        CatalogLoad load = await _world.Backup.LoadAsync(Game);
        _world.Backup.WriteSave("slot1.sav", "the saves on disk now", Game);
        _world.Backup.WriteSave("now-only.sav", "a file the archive lacks", Game);
        return (load, _world.Backup.Engine());
    }

    // A copy of a fixture in the game's archive folder under the given name; the fixture itself is only read.
    private StoredArchive Place(EngineServices engine, string fixture, string fileName)
    {
        Directory.CreateDirectory(ArchiveFolder);
        string path = Path.Combine(ArchiveFolder, fileName);
        File.Copy(Fixture(fixture), path);
        return _world.ArchiveAt(engine, path, Game);
    }

    private static string Fixture(string name) => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "Fixtures", "v1-over-v2", name));

    private string[] ArchiveNames() =>
        [.. Directory.EnumerateFiles(ArchiveFolder).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal)];

    private string[] Beside() =>
        [.. Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(SaveFolder)!).Order(StringComparer.Ordinal)];

    // What the save folder holds after a restore of this archive: its files outside the app's own folder, in the shape of TreeOf.
    private static SortedDictionary<string, string?> SavesOf(string archivePath)
    {
        SortedDictionary<string, string?> tree = new(StringComparer.Ordinal);
        using ZipArchive zip = ZipFile.OpenRead(archivePath);
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            if (!RestoreArchiveInspector.IsInReservedArea(entry.FullName) && !entry.FullName.EndsWith('/'))
            {
                using StreamReader reader = new(entry.Open());
                tree[entry.FullName] = reader.ReadToEnd();
            }
        }

        return tree;
    }
}
