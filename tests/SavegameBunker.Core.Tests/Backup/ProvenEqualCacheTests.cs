using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Domain;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// <see cref="ProvenEqualCache"/> on its own (BAK-10, OD24): what a remembered proof matches and what it does not.
/// Whether the engine remembers only a Content-level reuse is in <see cref="ReuseTests"/>.
/// </summary>
public sealed class ProvenEqualCacheTests
{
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

    private static ProvenEqualCache Remembered(out Snapshot live)
    {
        ProvenEqualCache cache = new();
        live = Live();
        cache.Remember(Game(), Archive(), live);
        return cache;
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-312")]
    public void A_remembered_proof_matches_the_same_game_archive_and_live_set()
    {
        ProvenEqualCache cache = Remembered(out Snapshot live);

        Assert.True(cache.IsProvenEqual(Game(), Archive(), live));
        Assert.True(cache.IsProvenEqual(Game(), Archive(), Live()), "a fresh walk of the same files is the same key");
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-312")]
    public void Nothing_is_proven_before_a_proof_is_remembered()
    {
        ProvenEqualCache cache = new();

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
    public void A_live_set_that_differs_in_any_file_or_folder_is_not_proven(string change)
    {
        ProvenEqualCache cache = Remembered(out _);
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
    public void A_different_archive_or_game_is_not_proven(string change)
    {
        ProvenEqualCache cache = Remembered(out Snapshot live);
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
    public void A_case_only_respelling_of_the_same_live_set_hits_the_remembered_proof()
    {
        ProvenEqualCache cache = Remembered(out _);
        Snapshot respelled = Live(
            [new FileEntry("SLOT.DAT", 10, Written, null), new FileEntry("Nested/Deep.dat", 20, Written, null)],
            ["EMPTY"]);

        Assert.True(cache.IsProvenEqual(Game(), Archive(), respelled));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-314")]
    public void An_nfc_and_nfd_spelling_are_two_keys_because_they_are_two_names()
    {
        const string Composed = "café.dat";
        const string Decomposed = "café.dat";
        ProvenEqualCache cache = new();
        cache.Remember(Game(), Archive(), Live([new FileEntry(Composed, 5, Written, null)], []));

        Assert.False(cache.IsProvenEqual(Game(), Archive(), Live([new FileEntry(Decomposed, 5, Written, null)], [])));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-315")]
    public void A_newer_proof_for_the_same_archive_replaces_the_older_one()
    {
        ProvenEqualCache cache = Remembered(out Snapshot first);
        Snapshot second = Live([new FileEntry("slot.dat", 10, Written.AddHours(1), null)], []);

        cache.Remember(Game(), Archive(), second);

        Assert.Equal(1, cache.Count);
        Assert.False(cache.IsProvenEqual(Game(), Archive(), first));
        Assert.True(cache.IsProvenEqual(Game(), Archive(), second));
    }
}
