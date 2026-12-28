using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Tests.Architecture;
using SavegameBunker.Core.Tests.Catalog;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// <see cref="ProvenEqualCache"/> on its own (BAK-10, OD24): what a remembered proof matches and what it does not.
/// Whether the engine remembers only a Content-level reuse is in <see cref="ReuseTests"/>.
/// </summary>
public sealed class ProvenEqualCacheTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private string ProofFile => _temp.Combine("local", "proven-equal.txt");

    // Every call is a new start of the app over the same file.
    private ProvenEqualCache Start() => new(new PhysicalFileOperations(TimeProvider.System), ProofFile);

    private static readonly DateTime Written = new(2026, 12, 11, 7, 0, 0, DateTimeKind.Utc);
    private static readonly DateTimeOffset Taken = new(2026, 12, 11, 8, 0, 0, TimeSpan.Zero);

    private static GameId Game(string id = "alpha") => GameId.Create(id)!;

    private static StoredArchive Archive(string game = "alpha", string path = "backups/alpha/2026-12-11_080000.zip", long size = 1000, DateTimeOffset? instant = null) =>
        new(Game(game), Path.GetFileName(path), path, ArchiveName.Parse(Path.GetFileName(path)), Taken.LocalDateTime, instant ?? Taken, ArchiveKind.Complete, false, size);

    private static Snapshot Live(IEnumerable<FileEntry>? files = null, IEnumerable<string>? folders = null) =>
        Snapshot.Create(
            "saves",
            Presence.Present,
            [.. files ?? [new FileEntry("slot.dat", 10, Written, null), new FileEntry("nested/deep.dat", 20, Written, null)]],
            [.. folders ?? ["empty"]],
            []);

    private async Task<(ProvenEqualCache Cache, Snapshot Live)> RememberedAsync()
    {
        ProvenEqualCache cache = Start();
        Snapshot live = Live();
        await cache.RememberAsync(Game(), Archive(), live);
        return (cache, live);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-312")]
    public async Task A_remembered_proof_matches_the_same_game_archive_and_live_set()
    {
        (ProvenEqualCache cache, Snapshot live) = await RememberedAsync();

        Assert.True(cache.IsProvenEqual(Game(), Archive(), live));
        Assert.True(cache.IsProvenEqual(Game(), Archive(), Live()), "a fresh walk of the same files is the same key");
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-312")]
    public void Nothing_is_proven_before_a_proof_is_remembered()
    {
        ProvenEqualCache cache = Start();

        Assert.False(cache.IsProvenEqual(Game(), Archive(), Live()));
        Assert.Equal(0, cache.Count);
    }

    [Theory]
    [InlineData("length")]
    [InlineData("time")]
    [InlineData("added file")]
    [InlineData("removed file")]
    [InlineData("added folder")]
    [InlineData("removed folder")]
    [InlineData("renamed file")]
    [Trait("Behavior", "BHV-BACKUP-313")]
    public async Task A_live_set_that_differs_in_any_file_or_folder_is_not_proven(string change)
    {
        (ProvenEqualCache cache, _) = await RememberedAsync();
        Snapshot changed = change switch
        {
            "length" => Live([new FileEntry("slot.dat", 11, Written, null), new FileEntry("nested/deep.dat", 20, Written, null)]),
            "time" => Live([new FileEntry("slot.dat", 10, Written.AddSeconds(1), null), new FileEntry("nested/deep.dat", 20, Written, null)]),
            "added file" => Live([new FileEntry("slot.dat", 10, Written, null), new FileEntry("nested/deep.dat", 20, Written, null), new FileEntry("new.dat", 1, Written, null)]),
            "removed file" => Live([new FileEntry("slot.dat", 10, Written, null)]),
            "added folder" => Live(folders: ["empty", "more"]),
            "removed folder" => Live(folders: []),
            _ => Live([new FileEntry("other.dat", 10, Written, null), new FileEntry("nested/deep.dat", 20, Written, null)]),
        };

        Assert.False(cache.IsProvenEqual(Game(), Archive(), changed));
    }

    [Theory]
    [InlineData("path")]
    [InlineData("size")]
    [InlineData("instant")]
    [InlineData("game")]
    [Trait("Behavior", "BHV-BACKUP-313")]
    public async Task A_different_archive_or_game_is_not_proven(string change)
    {
        (ProvenEqualCache cache, Snapshot live) = await RememberedAsync();
        StoredArchive other = change switch
        {
            "path" => Archive(path: "backups/alpha/2026-12-11_090000.zip"),
            "size" => Archive(size: 1001),
            "instant" => Archive(instant: Taken.AddTicks(1)),
            _ => Archive(game: "beta", path: "backups/beta/2026-12-11_080000.zip"),
        };

        Assert.False(cache.IsProvenEqual(change == "game" ? Game("beta") : Game(), other, live));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-314")]
    public async Task A_case_only_respelling_of_the_same_live_set_hits_the_remembered_proof()
    {
        (ProvenEqualCache cache, _) = await RememberedAsync();
        Snapshot respelled = Live(
            [new FileEntry("SLOT.DAT", 10, Written, null), new FileEntry("Nested/Deep.dat", 20, Written, null)],
            ["EMPTY"]);

        Assert.True(cache.IsProvenEqual(Game(), Archive(), respelled));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-314")]
    public async Task An_nfc_and_nfd_spelling_are_two_keys_because_they_are_two_names()
    {
        const string Composed = "café.dat";
        const string Decomposed = "café.dat";
        ProvenEqualCache cache = Start();
        await cache.RememberAsync(Game(), Archive(), Live([new FileEntry(Composed, 5, Written, null)], []));

        Assert.False(cache.IsProvenEqual(Game(), Archive(), Live([new FileEntry(Decomposed, 5, Written, null)], [])));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-315")]
    public async Task A_newer_proof_for_the_same_archive_replaces_the_older_one()
    {
        (ProvenEqualCache cache, Snapshot first) = await RememberedAsync();
        Snapshot second = Live([new FileEntry("slot.dat", 10, Written.AddHours(1), null)], []);

        await cache.RememberAsync(Game(), Archive(), second);

        Assert.Equal(1, cache.Count);
        Assert.False(cache.IsProvenEqual(Game(), Archive(), first));
        Assert.True(cache.IsProvenEqual(Game(), Archive(), second));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-357")]
    public async Task A_proof_is_still_known_after_a_restart_and_its_file_names_no_game_and_no_path()
    {
        await RememberedAsync();

        Assert.True(Start().IsProvenEqual(Game(), Archive(), Live()));
        Assert.Matches("^[0-9A-F]{64} [0-9A-F]{64}\n$", await File.ReadAllTextAsync(ProofFile, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a proof\n\0\0\0")]
    [Trait("Behavior", "BHV-BACKUP-357")]
    public async Task A_damaged_file_proves_nothing_and_the_next_proof_replaces_it(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ProofFile)!);
        await File.WriteAllTextAsync(ProofFile, content, TestContext.Current.CancellationToken);

        Assert.False(Start().IsProvenEqual(Game(), Archive(), Live()));
        await RememberedAsync();
        Assert.True(Start().IsProvenEqual(Game(), Archive(), Live()));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-357")]
    public async Task A_file_that_cannot_be_written_leaves_the_proof_to_the_session()
    {
        // A file where the folder should be: nothing below it can be made.
        await File.WriteAllTextAsync(_temp.Combine("local"), "x", TestContext.Current.CancellationToken);

        (ProvenEqualCache cache, Snapshot live) = await RememberedAsync();

        Assert.True(cache.IsProvenEqual(Game(), Archive(), live));
        Assert.False(Start().IsProvenEqual(Game(), Archive(), live));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-357")]
    public async Task The_oldest_proof_goes_when_the_file_is_full()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ProofFile)!);
        await RememberedAsync();
        string filler = string.Concat(Enumerable.Range(1, ProvenEqualCache.MaxProofs - 1).Select(i => $"{i:X64} {i:X64}\n"));
        await File.AppendAllTextAsync(ProofFile, filler, TestContext.Current.CancellationToken);
        ProvenEqualCache full = Start();
        Assert.True(full.IsProvenEqual(Game(), Archive(), Live()));

        await full.RememberAsync(Game("beta"), Archive("beta"), Live());

        Assert.Equal(ProvenEqualCache.MaxProofs, full.Count);
        Assert.False(full.IsProvenEqual(Game(), Archive(), Live()));
        Assert.True(full.IsProvenEqual(Game("beta"), Archive("beta"), Live()));
    }
}
