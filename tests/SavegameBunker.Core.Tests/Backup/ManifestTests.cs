using System.Text;
using System.Text.Json.Nodes;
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
    private const string SomeTime = "2026-12-10T08:00:00.0000000Z";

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

    private static Manifest Sample() => Manifest.Create(
        "some-game",
        "%DOCUMENTS%/Some Game",
        Created,
        [
            new ManifestFile("a/b.dat", 10, new DateTime(2026, 12, 10, 8, 0, 1, DateTimeKind.Utc), HashA),
            new ManifestFile("c.dat", 0, new DateTime(2026, 12, 9, 7, 6, 5, DateTimeKind.Utc), HashB),
        ],
        ["e"],
        [],
        []);

    private static JsonObject Valid() => JsonNode.Parse(ManifestJson.Serialize(Sample()))!.AsObject();

    private static byte[] Bytes(JsonObject json) => Encoding.UTF8.GetBytes(json.ToJsonString());

    private static Func<JsonObject, byte[]> Edit(Action<JsonObject> change) => json =>
    {
        change(json);
        return Bytes(json);
    };

    private static JsonObject FirstFile(JsonObject json) => json["files"]![0]!.AsObject();

    private static JsonObject FileRow(string path) =>
        new() { ["path"] = path, ["length"] = 1, ["lastWriteUtc"] = SomeTime, ["sha256"] = HashA };

    private static void AddSkipped(JsonObject json, string path = "locked.dat", string reason = "sharingViolation")
    {
        json["skipped"] = new JsonArray(new JsonObject { ["path"] = path, ["reason"] = reason });
    }

    private static readonly Dictionary<string, Func<JsonObject, byte[]>> Refusals = new()
    {
        ["not json"] = _ => Encoding.UTF8.GetBytes("this is not json"),
        ["empty input"] = _ => [],
        ["byte order mark"] = json => [.. new byte[] { 0xEF, 0xBB, 0xBF }, .. Bytes(json)],
        ["json null"] = _ => Encoding.UTF8.GetBytes("null"),
        ["json array"] = _ => Encoding.UTF8.GetBytes("[]"),
        ["format differs"] = Edit(j => j["format"] = "something-else"),
        ["version 0"] = Edit(j => j["version"] = 0),
        ["version 2"] = Edit(j => j["version"] = 2),
        ["unknown property"] = Edit(j => j["extra"] = 1),
        ["archive kind property"] = Edit(j => j["kind"] = "complete"),
        ["unknown file property"] = Edit(j => FirstFile(j)["mode"] = 7),
        ["missing files"] = Edit(j => j.Remove("files")),
        ["missing complete"] = Edit(j => j.Remove("complete")),
        ["missing file hash"] = Edit(j => FirstFile(j).Remove("sha256")),
        ["null game id"] = Edit(j => j["gameId"] = null),
        ["null file path"] = Edit(j => FirstFile(j)["path"] = null),
        ["traversal path"] = Edit(j => FirstFile(j)["path"] = "../x.dat"),
        ["rooted path"] = Edit(j => FirstFile(j)["path"] = "/abs/x.dat"),
        ["drive path"] = Edit(j => FirstFile(j)["path"] = "C:x.dat"),
        ["reserved name"] = Edit(j => FirstFile(j)["path"] = "dir/con.txt"),
        ["backslash path"] = Edit(j => FirstFile(j)["path"] = "dir\\x.dat"),
        ["file path with trailing slash"] = Edit(j => FirstFile(j)["path"] = "dir/"),
        ["empty file path"] = Edit(j => FirstFile(j)["path"] = ""),
        ["duplicate differing in case"] = Edit(j => j["files"] = new JsonArray(FileRow("Save.dat"), FileRow("save.dat"))),
        ["file and empty directory share a path"] = Edit(j => j["emptyDirectories"] = new JsonArray("A/B.dat")),
        ["hash of 63 characters"] = Edit(j => FirstFile(j)["sha256"] = HashA[..63]),
        ["hash of 65 characters"] = Edit(j => FirstFile(j)["sha256"] = HashA + "0"),
        ["hash with a non-hex character"] = Edit(j => FirstFile(j)["sha256"] = "g" + HashA[1..]),
        ["hash in upper case"] = Edit(j => FirstFile(j)["sha256"] = HashA.ToUpperInvariant()),
        ["negative length"] = Edit(j => FirstFile(j)["length"] = -1),
        ["file time without Z"] = Edit(j => FirstFile(j)["lastWriteUtc"] = "2026-12-10T08:00:00.0000000"),
        ["file time with an offset"] = Edit(j => FirstFile(j)["lastWriteUtc"] = "2026-12-10T09:00:00.0000000+01:00"),
        ["file time not a time"] = Edit(j => FirstFile(j)["lastWriteUtc"] = "yesterday"),
        ["created time without Z"] = Edit(j => j["createdUtc"] = "2026-12-11T03:51:14.0000000"),
        ["created time with an offset"] = Edit(j => j["createdUtc"] = "2026-12-11T04:51:14.0000000+01:00"),
        ["file time in year 1"] = Edit(j => FirstFile(j)["lastWriteUtc"] = "0001-01-01T00:00:00.0000000Z"),
        ["file time just before 1601"] = Edit(j => FirstFile(j)["lastWriteUtc"] = "1600-12-31T23:59:59.9999999Z"),
        ["created time just before 1601"] = Edit(j => j["createdUtc"] = "1600-12-31T23:59:59.9999999Z"),
        ["complete with a skipped entry"] = Edit(j => AddSkipped(j)),
        ["incomplete without a skipped entry"] = Edit(j => j["complete"] = false),
        ["traversal empty directory"] = Edit(j => j["emptyDirectories"] = new JsonArray("../e")),
        ["traversal skipped path"] = Edit(j =>
        {
            AddSkipped(j, "../locked.dat");
            j["complete"] = false;
        }),
        ["unknown skipped reason"] = Edit(j =>
        {
            AddSkipped(j, reason: "gremlins");
            j["complete"] = false;
        }),
        ["null file entry"] = Edit(j => j["files"] = new JsonArray(null, FileRow("x.dat"))),
        ["null empty directory entry"] = Edit(j => j["emptyDirectories"] = new JsonArray(null, "x")),
        ["null skipped entry"] = Edit(j => j["skipped"] = new JsonArray(null, null)),
        ["null changed-while-read entry"] = Edit(j => j["changedWhileRead"] = new JsonArray(null, "x.dat")),
        ["traversal changed-while-read path"] = Edit(j => j["changedWhileRead"] = new JsonArray("../x.dat")),
    };

    /// <summary>The name of each refusal row.</summary>
    public static TheoryData<string> RefusalNames => new(Refusals.Keys);

    [Theory]
    [MemberData(nameof(RefusalNames))]
    [Trait("Behavior", "BHV-BACKUP-202")]
    public void A_manifest_that_is_malformed_unsupported_or_hostile_is_refused_and_never_throws(string row)
    {
        byte[] bytes = Refusals[row](Valid());

        Result<Manifest> result = ManifestJson.Parse(bytes, "game.zip");

        Assert.False(result.IsSuccess, row);
        Assert.False(result.IsCancelled);
        Assert.NotNull(result.Error);
        Assert.Equal(ErrorCode.ArchiveManifestInvalid, result.Error.Code);
        Assert.Equal(["game.zip"], result.Error.Arguments);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-202")]
    public void The_valid_base_the_refusal_rows_start_from_is_accepted()
    {
        Assert.True(ManifestJson.Parse(Bytes(Valid()), "game.zip").IsSuccess);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-202")]
    public void A_file_time_at_the_first_instant_the_file_system_can_hold_is_accepted()
    {
        JsonObject floor = Valid();
        FirstFile(floor)["lastWriteUtc"] = "1601-01-01T00:00:00.0000000Z";

        Assert.True(ManifestJson.Parse(Bytes(floor), "game.zip").IsSuccess);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-336")]
    public void Two_names_that_differ_only_in_normalization_form_are_two_files_and_both_are_accepted()
    {
        JsonObject pair = Valid();
        pair["files"] = new JsonArray(FileRow("\u00e9.dat"), FileRow("e\u0301.dat"));

        Result<Manifest> result = ManifestJson.Parse(Bytes(pair), "game.zip");

        Assert.True(result.IsSuccess, result.Error?.Detail);
        Assert.Equal(["e\u0301.dat", "\u00e9.dat"], result.Value!.Files.Select(f => f.Path).Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-203")]
    public void A_manifest_over_the_size_limit_is_refused_before_it_is_parsed()
    {
        byte[] valid = Bytes(Valid());
        byte[] padded = new byte[Manifest.MaxBytes + 1];
        valid.CopyTo(padded, 0);
        Array.Fill(padded, (byte)0x20, valid.Length, padded.Length - valid.Length);

        Assert.True(ManifestJson.Parse(valid, "game.zip").IsSuccess);
        Assert.False(ManifestJson.Parse(padded, "game.zip").IsSuccess);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-204")]
    public void A_manifest_with_no_files_is_accepted_when_it_holds_an_empty_directory_or_a_skipped_entry()
    {
        JsonObject onlyDirectory = Valid();
        onlyDirectory["files"] = new JsonArray();
        Result<Manifest> directory = ManifestJson.Parse(Bytes(onlyDirectory), "game.zip");
        Assert.True(directory.IsSuccess);
        Assert.Empty(directory.Value!.Files);
        Assert.Equal(["e"], directory.Value.EmptyDirectories);

        JsonObject onlySkipped = Valid();
        onlySkipped["files"] = new JsonArray();
        onlySkipped["emptyDirectories"] = new JsonArray();
        AddSkipped(onlySkipped);
        onlySkipped["complete"] = false;
        Result<Manifest> skipped = ManifestJson.Parse(Bytes(onlySkipped), "game.zip");
        Assert.True(skipped.IsSuccess);
        Assert.False(skipped.Value!.IsComplete);
        Assert.Equal(new UnreadablePath("locked.dat", UnreadableReason.SharingViolation), Assert.Single(skipped.Value.Skipped));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-205")]
    public void The_bytes_do_not_depend_on_the_order_the_folder_was_walked_in()
    {
        ManifestFile[] files = [.. Sample().Files];

        Manifest forward = Manifest.Create(
            "g", "t", Created, files, ["z", "a/b", "A"],
            [new UnreadablePath("y", UnreadableReason.Other), new UnreadablePath("x", UnreadableReason.AccessDenied)], ["q", "p"]);
        Manifest backward = Manifest.Create(
            "g", "t", Created, [.. files.Reverse()], ["A", "a/b", "z"],
            [new UnreadablePath("x", UnreadableReason.AccessDenied), new UnreadablePath("y", UnreadableReason.Other)], ["p", "q"]);

        Assert.Equal(ManifestJson.Serialize(forward), ManifestJson.Serialize(backward));
        Assert.Equal(["A", "a/b", "z"], forward.EmptyDirectories);
        Assert.Equal(["a/b.dat", "c.dat"], forward.Files.Select(f => f.Path));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-206")]
    public void Serializing_a_parsed_manifest_gives_the_same_bytes_and_so_does_a_second_serialization()
    {
        Manifest manifest = Manifest.Create(
            "g", "t", Created, Sample().Files, ["e"], [new UnreadablePath("locked.dat", UnreadableReason.CloudUnavailable)], ["a/b.dat"]);

        byte[] first = ManifestJson.Serialize(manifest);
        byte[] second = ManifestJson.Serialize(manifest);
        Result<Manifest> parsed = ManifestJson.Parse(first, "game.zip");

        Assert.Equal(first, second);
        Assert.True(parsed.IsSuccess, parsed.Error?.Detail);
        Assert.Equal(first, ManifestJson.Serialize(parsed.Value!));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-207")]
    public void The_manifest_is_utf8_without_a_byte_order_mark_and_non_ascii_paths_survive()
    {
        const string path = "\u00e9/\U0001F600.dat";
        Manifest manifest = Manifest.Create(
            "g", "%DOCUMENTS%/\u00e9\U0001F600", Created, [new ManifestFile(path, 1, Created, HashA)], [], [], []);

        byte[] bytes = ManifestJson.Serialize(manifest);
        Result<Manifest> parsed = ManifestJson.Parse(bytes, "game.zip");

        Assert.Equal((byte)'{', bytes[0]);
        Assert.True(parsed.IsSuccess, parsed.Error?.Detail);
        Assert.Equal(path, Assert.Single(parsed.Value!.Files).Path);
        Assert.Equal("%DOCUMENTS%/\u00e9\U0001F600", parsed.Value.SaveDirTemplate);
        Assert.Equal(bytes, ManifestJson.Serialize(parsed.Value));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-208")]
    public void The_manifest_names_no_archive_kind_and_no_pre_restore_marker()
    {
        string[] names =
        [
            .. Valid().Select(p => p.Key),
            .. typeof(Manifest).GetProperties().Select(p => p.Name),
        ];

        Assert.DoesNotContain(names, n => n.Contains("kind", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(names, n => n.Contains("restore", StringComparison.OrdinalIgnoreCase));
    }
}
