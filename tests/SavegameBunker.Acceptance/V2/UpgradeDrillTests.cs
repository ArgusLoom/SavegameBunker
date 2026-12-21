using System.Security.Cryptography;
using SavegameBunker.Acceptance.World;
using SavegameBunker.Core;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Catalog;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.Progress;
using SavegameBunker.Core.Restore;

namespace SavegameBunker.Acceptance.V2;

/// <summary>
/// The upgrade drill (MILESTONE-CONTEXT W3, APP-08): a player who ran v1 opens the backup folder v1 filled, in v2. Two games, three
/// archives written by v1 itself, one of them renamed by the player. The drill lists them, restores from them, copies the whole backup
/// folder to a new place the way the app's "change backup folder" does, lists them again from there and restores once more. It works on
/// copies of the fixtures in a temp world and never touches the fixture files, and it takes the real engine from <see cref="V2Driver"/>,
/// so it runs on both platforms. The class name does not end in _V2: it pairs with no contract, because it tells one story across
/// several services instead of asserting one operation through the neutral driver.
/// </summary>
public sealed class UpgradeDrillTests
{
    private const string FirstGame = "fixture-game";
    private const string SecondGame = "second-game";
    private const string V1Name = "2026-12-08_100341.zip";
    private const string RenamedName = "renamed-by-user.zip";

    // What the v1 archives hold: the same two files in all of them (see Fixtures/README.md).
    private static readonly string[] FixtureFiles = ["slot1.sav", "profile/settings.cfg"];

    // v1 ordered by the name's stamp; v2 orders by the file's last-write time, so the copies get times that say the same.
    private static readonly DateTime PlainWritten = new(2026, 12, 8, 10, 3, 41, DateTimeKind.Utc);
    private static readonly DateTime RenamedWritten = new(2026, 12, 9, 18, 30, 0, DateTimeKind.Utc);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-355")]
    [Trait("Slice", "Restore")]
    public async Task A_v1_backup_folder_is_listed_and_restored_and_stays_usable_after_a_move_to_a_new_folder()
    {
        using Drill drill = Drill.Create();

        // Step 1: v2 opens the games list and lists what v1 wrote, the renamed archive included, newest first.
        CatalogLoad load = await drill.OpenAsync(drill.OldRoot);
        Assert.Equal([RenamedName, V1Name], drill.Names(drill.OldRoot, FirstGame));
        Assert.Equal([V1Name], drill.Names(drill.OldRoot, SecondGame));

        // Step 2: the renamed archive restores. The two fixture files are in the save folder and the earlier saves are in a new archive.
        await drill.RestoreAsync(load, FirstGame, drill.OldRoot, RenamedName);
        drill.AssertSaveFolderIsTheFixture(FirstGame);
        Assert.Equal(3, drill.Names(drill.OldRoot, FirstGame).Count);

        // Step 3: the second game restores from a plain v1 archive, with the same checks.
        await drill.RestoreAsync(load, SecondGame, drill.OldRoot, V1Name);
        drill.AssertSaveFolderIsTheFixture(SecondGame);
        Assert.Equal(2, drill.Names(drill.OldRoot, SecondGame).Count);

        // Step 4: the check the app makes after a restore. The plan expected "not changed", but the engine cannot say it for a v1 archive:
        // the safety copy is the first archive with a manifest and so the baseline, and a v1 archive has no manifest to match the saves
        // against (StatusEngine.FindOlderMatchAsync, D-04). The row reads Changed and one Back up press settles it; no data is at risk.
        // This is pinned as found, and reported to the owner as an open question of the upgrade path (07-13 SUMMARY).
        Assert.Equal(StatusVerdictKind.Changed, await drill.VerdictAfterAsync(load, FirstGame, drill.OldRoot, RenamedName));
        Assert.Equal(StatusVerdictKind.Changed, await drill.VerdictAfterAsync(load, SecondGame, drill.OldRoot, V1Name));

        // Step 5: a new, empty folder lacks every archive; the copy brings all of them and the old folder stays as it was.
        string[] before = Drill.Fingerprint(drill.OldRoot);
        RootComparison comparison = await drill.CompareAsync(drill.OldRoot, drill.NewRoot);
        Assert.Equal(5, comparison.TotalArchives);
        Assert.Equal(comparison.TotalArchives, comparison.MissingArchives);
        RelocationReport report = await drill.CopyAsync(drill.OldRoot, drill.NewRoot);
        Assert.Equal(5, report.Games.Sum(game => game.Copied));
        Assert.All(report.Games, game => Assert.Empty(game.Problems));
        Assert.Equal(before, Drill.Fingerprint(drill.OldRoot));
        Assert.Equal(before, Drill.Fingerprint(drill.NewRoot));

        // Step 6: the games list names the new folder, and both games list the same archives in the same order from there.
        CatalogLoad moved = await drill.SwitchToAsync(drill.NewRoot);
        Assert.Equal(drill.Names(drill.OldRoot, FirstGame), drill.Names(drill.NewRoot, FirstGame));
        Assert.Equal(drill.Names(drill.OldRoot, SecondGame), drill.Names(drill.NewRoot, SecondGame));
        Assert.Equal(drill.NewRoot, drill.ResolveRoot(moved));

        // Step 7: a restore from the new folder works, with the same result.
        drill.Scribble(FirstGame);
        await drill.RestoreAsync(moved, FirstGame, drill.NewRoot, RenamedName);
        drill.AssertSaveFolderIsTheFixture(FirstGame);
        Assert.Equal(StatusVerdictKind.Changed, await drill.VerdictAfterAsync(moved, FirstGame, drill.NewRoot, RenamedName));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-355")]
    [Trait("Slice", "Restore")]
    public async Task An_archive_the_player_renamed_in_v1_is_listed_without_a_v1_name_and_restores()
    {
        using Drill drill = Drill.Create();
        CatalogLoad load = await drill.OpenAsync(drill.OldRoot);

        StoredArchive renamed = drill.Engine.Archives.List(drill.OldRoot, GameId.Create(FirstGame)!).Archives[0];

        Assert.Equal(RenamedName, renamed.FileName);
        Assert.Null(renamed.Name);
        Assert.Equal(ArchiveKind.Complete, renamed.Kind);
        await drill.RestoreAsync(load, FirstGame, drill.OldRoot, RenamedName);
        drill.AssertSaveFolderIsTheFixture(FirstGame);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-355")]
    [Trait("Slice", "Restore")]
    public async Task Copying_to_a_new_folder_leaves_the_v1_folder_byte_identical_and_a_second_copy_copies_nothing()
    {
        using Drill drill = Drill.Create();
        await drill.OpenAsync(drill.OldRoot);
        string[] before = Drill.Fingerprint(drill.OldRoot);

        RelocationReport first = await drill.CopyAsync(drill.OldRoot, drill.NewRoot);
        RelocationReport second = await drill.CopyAsync(drill.OldRoot, drill.NewRoot);

        Assert.Equal(3, first.Games.Sum(game => game.Copied));
        Assert.Equal(0, second.Games.Sum(game => game.Copied));
        Assert.Equal(3, second.Games.Sum(game => game.AlreadyPresent));
        Assert.Equal(before, Drill.Fingerprint(drill.OldRoot));
        Assert.Equal(before, Drill.Fingerprint(drill.NewRoot));
    }

    /// <summary>One drill's world: copies of the fixtures under their v1 names, a games list, and the real engine over it.</summary>
    private sealed class Drill : IDisposable
    {
        private readonly TestWorld _world;
        private readonly V2Driver _driver = new();
        private readonly List<GameId> _games = [GameId.Create(FirstGame)!, GameId.Create(SecondGame)!];
        private CatalogSession? _session;
        private long _operations;

        private Drill(TestWorld world)
        {
            _world = world;
            OldRoot = world.Root.Combine("v1-backups");
            NewRoot = world.Root.Combine("v2-backups");
        }

        public string OldRoot { get; }

        public string NewRoot { get; }

        public EngineServices Engine => _driver.Engine;

        public static Drill Create()
        {
            var drill = new Drill(TestWorld.Create());
            drill.Seed(FirstGame, V1Name, "plain.zip", PlainWritten);
            drill.Seed(FirstGame, RenamedName, RenamedName, RenamedWritten);
            drill.Seed(SecondGame, V1Name, "plain.zip", PlainWritten);

            // The saves the player had before the restore: other bytes under the fixture's names, and a file the archives lack.
            foreach (string game in new[] { FirstGame, SecondGame })
            {
                drill.Scribble(game);
            }

            return drill;
        }

        public void Dispose() => _world.Dispose();

        /// <summary>Opens the games list with <paramref name="root"/> as its backup folder; the games name their temp save folders.</summary>
        public async Task<CatalogLoad> OpenAsync(string root)
        {
            string path = _world.WriteCatalog(
                root,
                (FirstGame, "Fixture Game", _world.SaveDir(FirstGame)),
                (SecondGame, "Second Game", _world.SaveDir(SecondGame)));
            _session = await Engine.Catalog.OpenAsync(path, Ct);
            Assert.Null(_session.Current.Fatal);
            Assert.Equal(2, _session.Current.Data.Games.Count);
            return _session.Current;
        }

        /// <summary>The way the app's "change backup folder" ends: the one catalog writer, then a reload.</summary>
        public async Task<CatalogLoad> SwitchToAsync(string root)
        {
            CatalogSession session = _session ?? throw new InvalidOperationException("The games list was not opened.");
            CatalogSaveResult saved = await session.SaveAsync(
                session.Current.Data with { BackupRootTemplate = root.Replace('\\', '/') },
                new CatalogEdit(CatalogEditKind.ChangeBackupFolder, null, 0),
                Ct);
            Assert.True(saved.IsSaved, saved.Error?.Code.ToString());
            return await session.ReloadAsync(Ct);
        }

        public string ResolveRoot(CatalogLoad load)
        {
            var root = Engine.Catalog.ResolveBackupRoot(load.Data.BackupRootTemplate, load.Path);
            Assert.True(root.IsSuccess);
            return root.Value!;
        }

        /// <summary>The file names the listing returns for a game under a backup folder, newest first.</summary>
        public IReadOnlyList<string> Names(string root, string game)
        {
            ArchiveListing listing = Engine.Archives.List(root, GameId.Create(game)!);
            Assert.True(listing.Readable);
            return [.. listing.Archives.Select(archive => archive.FileName)];
        }

        /// <summary>Restores <paramref name="archiveName"/> of a game with a yes, and returns what the engine says.</summary>
        public async Task RestoreAsync(CatalogLoad load, string game, string root, string archiveName)
        {
            GameId id = GameId.Create(game)!;
            StoredArchive archive = Engine.Archives.List(root, id).Archives.Single(listed => listed.FileName == archiveName);
            RestoreOutcome outcome = await Engine.Restore.RestoreAsync(
                new RestoreRequest(load, id, archive, new OperationId(Interlocked.Increment(ref _operations))),
                (_, _) => ValueTask.FromResult(true),
                onSwapBegin: null,
                progress: null,
                Ct);
            RestoreRestored restored = outcome.Match(
                restored: restored => restored,
                declined: _ => throw new InvalidOperationException("The restore was declined."),
                stopped: _ => throw new InvalidOperationException("The restore stopped."),
                failed: failed => throw new InvalidOperationException("The restore failed: " + failed.Error.Code),
                cancelled: _ => throw new InvalidOperationException("The restore was cancelled."));

            // The earlier saves were not thrown away: they are in the archive the restore made first, in the same folder.
            Assert.NotNull(restored.SafetyCopy);
            string earlier = restored.SafetyCopy.FullPath;
            Assert.Equal(EarlierBytes(game, "slot1.sav"), ArchiveInspector.ReadEntryBytes(earlier, "slot1.sav"));
            Assert.Equal(EarlierBytes(game, "earlier-only.sav"), ArchiveInspector.ReadEntryBytes(earlier, "earlier-only.sav"));
        }

        public void AssertSaveFolderIsTheFixture(string game)
        {
            string save = _world.SaveDir(game);
            string plain = FixtureArchive("plain.zip");
            Assert.Equal(
                FixtureFiles.Order(StringComparer.Ordinal),
                Directory.EnumerateFiles(save, "*", SearchOption.AllDirectories)
                    .Select(file => Path.GetRelativePath(save, file).Replace('\\', '/'))
                    .Order(StringComparer.Ordinal));
            foreach (string name in FixtureFiles)
            {
                Assert.Equal(ArchiveInspector.ReadEntryBytes(plain, name), File.ReadAllBytes(Path.Combine(save, name)));
            }
        }

        /// <summary>The verdict of the check the app makes after a restore of <paramref name="archiveName"/>.</summary>
        public async Task<StatusVerdictKind> VerdictAfterAsync(CatalogLoad load, string game, string root, string archiveName)
        {
            StoredArchive restored = Engine.Archives.List(root, GameId.Create(game)!).Archives.Single(listed => listed.FileName == archiveName);
            StatusReport report = await Engine.Status.CheckAsync(load, GameId.Create(game)!, restored.TakenAt, Ct);
            return report.Verdict.Kind;
        }

        public async Task<RootComparison> CompareAsync(string from, string to)
        {
            var result = await Engine.Relocator.CompareRootsAsync(from, to, _games, Ct);
            Assert.True(result.IsSuccess, result.Error?.Code.ToString());
            return result.Value!;
        }

        public async Task<RelocationReport> CopyAsync(string from, string to)
        {
            var result = await Engine.Relocator.RelocateAsync(from, to, _games, null, new OperationId(Interlocked.Increment(ref _operations)), Ct);
            Assert.True(result.IsSuccess, result.Error?.Code.ToString());
            return result.Value!;
        }

        /// <summary>One line per file under <paramref name="root"/>: its relative path and its SHA-256, in path order.</summary>
        public static string[] Fingerprint(string root) =>
        [
            .. Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(root, file).Replace('\\', '/') + " " + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))))
                .Order(StringComparer.Ordinal),
        ];

        /// <summary>Puts the player's own saves into a game's folder: the fixture's names with other bytes, and one more file.</summary>
        public void Scribble(string game)
        {
            string save = _world.SaveDir(game);
            foreach (string file in Directory.EnumerateFileSystemEntries(save).ToArray())
            {
                if (Directory.Exists(file))
                {
                    Directory.Delete(file, recursive: true);
                }
                else
                {
                    File.Delete(file);
                }
            }

            _world.WriteFile(Path.Combine("saves", game, "slot1.sav"), EarlierText(game, "slot1.sav"));
            _world.WriteFile(Path.Combine("saves", game, "earlier-only.sav"), EarlierText(game, "earlier-only.sav"));
        }

        private static string EarlierText(string game, string name) => "the player's own " + name + " of " + game;

        private static byte[] EarlierBytes(string game, string name) => System.Text.Encoding.UTF8.GetBytes(EarlierText(game, name));

        // A copy of a fixture under the name v1 gave it, with the write time the name says. The fixture file itself is only read.
        private void Seed(string game, string v1Name, string fixture, DateTime written)
        {
            string target = Path.Combine(OldRoot, game, v1Name);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(FixtureArchive(fixture), target);
            File.SetLastWriteTimeUtc(target, written);
        }

        private static string FixtureArchive(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", "archives", "v1", name);
    }
}
