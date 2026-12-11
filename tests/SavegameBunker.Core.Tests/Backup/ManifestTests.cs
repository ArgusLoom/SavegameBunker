using SavegameBunker.Core.Backup;
using SavegameBunker.Core.Outcomes;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// BAK-01: the v2 manifest format. It round-trips a Snapshot, its bytes do not depend on walk order,
/// and a manifest that is malformed, unsupported or hostile is refused, never read as legacy (C1).
/// </summary>
public sealed class ManifestTests
{
    private const string HashA = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string HashB = "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";

    private static readonly DateTime Created = new(2026, 12, 11, 3, 51, 14, DateTimeKind.Utc);

    private static Snapshot SampleSnapshot() => Snapshot.Create(
        @"C:\Saves\Some Game",
        Presence.Present,
        [
            new FileEntry("slot1/save.dat", 1234, new DateTime(2026, 12, 10, 8, 0, 1, DateTimeKind.Utc).AddTicks(1234567), HashA),
            new FileEntry("config.ini", 12, new DateTime(2026, 12, 9, 7, 6, 5, DateTimeKind.Utc), HashB),
            new FileEntry("slot2/deep/er/profile.bin", 0, new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), HashA),
        ],
        ["empty", "slot2/also-empty"],
        []);

    private static Manifest FromSnapshot(Snapshot snapshot) => Manifest.Create(
        "some-game",
        "%DOCUMENTS%/Some Game",
        Created,
        [.. snapshot.Files.Select(f => new ManifestFile(f.RelativePath, f.Length, f.LastWriteUtc, f.Sha256Hex!))],
        snapshot.EmptyDirectories,
        snapshot.Unreadable,
        []);

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-201")]
    public void A_snapshot_survives_manifest_serialization_and_parsing_with_content_level_equality()
    {
        Snapshot original = SampleSnapshot();

        byte[] bytes = ManifestJson.Serialize(FromSnapshot(original));
        Result<Manifest> parsed = ManifestJson.Parse(bytes, "game.zip");

        Assert.True(parsed.IsSuccess, parsed.Error?.Detail);
        Snapshot roundTripped = parsed.Value!.ToSnapshot(original.Root);
        Assert.True(Diff.Compare(original, roundTripped, DiffOptions.ContentExact).IsEqual);
        Assert.Equal(original.EmptyDirectories.Order(StringComparer.Ordinal), roundTripped.EmptyDirectories);
        Assert.Equal("some-game", parsed.Value.GameId);
        Assert.Equal("%DOCUMENTS%/Some Game", parsed.Value.SaveDirTemplate);
        Assert.Equal(Created, parsed.Value.CreatedUtc);
        Assert.True(parsed.Value.IsComplete);
    }
}
