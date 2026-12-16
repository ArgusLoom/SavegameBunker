using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Tests.Architecture;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// <see cref="ArchiveVerifier"/>: reads every entry to the end and holds an archive to its manifest, so a
/// silently damaged or tampered archive is never taken for a good one (BAK-04, T-04-14 to T-04-16). Archives
/// are crafted in a temp folder with <see cref="ZipArchive"/>; the committed fixtures are only read.
/// </summary>
public sealed class ArchiveVerifierTests : IDisposable
{
    private static readonly DateTime Stamp = new(2026, 12, 11, 8, 0, 0, DateTimeKind.Utc);
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly TempFolder _temp = new();
    private readonly FakeTimeProvider _clock = new();
    private readonly ArchiveVerifier _verifier;

    public ArchiveVerifierTests()
    {
        _verifier = new ArchiveVerifier(new PhysicalFileOperations(_clock), _clock);
    }

    public void Dispose() => _temp.Dispose();

    // ------------------------------------------------------------------ membership

    public static TheoryData<string> MembershipShapes =>
    [
        "extra-payload-entry",
        "manifest-file-missing-from-payload",
        "case-pair",
        "extra-folder-entry",
        "manifest-folder-missing-from-payload",
        "refused-name",
        "entry-spelled-in-another-case",
    ];

    [Theory]
    [MemberData(nameof(MembershipShapes))]
    [Trait("Behavior", "BHV-BACKUP-269")]
    public async Task A_payload_that_is_not_exactly_what_the_manifest_lists_is_corrupt_and_names_its_reason(string shape)
    {
        byte[] data = "payload"u8.ToArray();
        string path = shape switch
        {
            "extra-payload-entry" => Craft("m.zip", [("a.dat", data), ("extra.dat", data)], Manifest(("a.dat", data))),
            "manifest-file-missing-from-payload" => Craft("m.zip", [("a.dat", data)], Manifest(("a.dat", data), ("b.dat", data))),
            "case-pair" => Craft("m.zip", [("a.dat", data), ("A.dat", data)], Manifest(("a.dat", data))),
            "extra-folder-entry" => Craft("m.zip", [("a.dat", data)], Manifest(("a.dat", data)), directories: ["unlisted"]),
            "manifest-folder-missing-from-payload" => Craft("m.zip", [("a.dat", data)], Manifest(["listed"], ("a.dat", data))),
            "refused-name" => Craft("m.zip", [("a.dat", data), ("CON", data)], Manifest(("a.dat", data))),
            "entry-spelled-in-another-case" => Craft("m.zip", [("A.dat", data)], Manifest(("a.dat", data))),
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        };

        Result<VerifiedArchive> result = await _verifier.VerifyAsync(path, null, TestContext.Current.CancellationToken);

        AssertCorrupt(result, path);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-270")]
    public async Task A_payload_whose_bytes_differ_from_the_manifest_hash_at_the_same_length_is_corrupt()
    {
        // NoCompression keeps the bytes as they are, so this is the damage a CRC-less reader would not see.
        string path = Craft("flip.zip", [("a.dat", "AAAAAAAA"u8.ToArray())], Manifest(("a.dat", "BBBBBBBB"u8.ToArray())));

        Result<VerifiedArchive> result = await _verifier.VerifyAsync(path, null, TestContext.Current.CancellationToken);

        AssertCorrupt(result, path);
        Assert.Contains("SHA-256", result.Error!.Detail, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-270")]
    public async Task A_payload_longer_or_shorter_than_the_manifest_length_is_corrupt()
    {
        byte[] listed = "12345678"u8.ToArray();
        string longer = Craft("longer.zip", [("a.dat", "123456789"u8.ToArray())], Manifest(("a.dat", listed)));
        string shorter = Craft("shorter.zip", [("a.dat", "1234567"u8.ToArray())], Manifest(("a.dat", listed)));

        AssertCorrupt(await _verifier.VerifyAsync(longer, null, TestContext.Current.CancellationToken), longer);
        AssertCorrupt(await _verifier.VerifyAsync(shorter, null, TestContext.Current.CancellationToken), shorter);
    }

    [Theory]
    [InlineData("truncated")]
    [InlineData("random-bytes")]
    [InlineData("flipped-payload-byte")]
    [InlineData("zero-length-file")]
    [Trait("Behavior", "BHV-BACKUP-271")]
    public async Task A_damaged_or_foreign_file_is_an_outcome_never_an_exception(string damage)
    {
        byte[] data = [.. Enumerable.Range(0, 5000).Select(i => (byte)((i * 31) % 251))];
        string good = Craft("good.zip", [("a.dat", data)], Manifest(("a.dat", data)), CompressionLevel.Optimal);
        byte[] bytes = await File.ReadAllBytesAsync(good, TestContext.Current.CancellationToken);
        byte[] damaged = damage switch
        {
            "truncated" => bytes[..(bytes.Length / 2)],
            "random-bytes" => RandomNumberGenerator.GetBytes(4000),
            "flipped-payload-byte" => Flip(bytes, 30 + "a.dat".Length + 40),
            "zero-length-file" => [],
            _ => throw new ArgumentOutOfRangeException(nameof(damage)),
        };
        string path = _temp.Combine("damaged.zip");
        await File.WriteAllBytesAsync(path, damaged, TestContext.Current.CancellationToken);

        Result<VerifiedArchive> result = await _verifier.VerifyAsync(path, null, TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Error!.Code, new[] { ErrorCode.ArchiveCorrupt, ErrorCode.ArchiveUnreadable, ErrorCode.ArchiveManifestInvalid });
        Assert.Equal(path, result.Error.Arguments[0]);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-271")]
    public async Task A_missing_archive_passes_the_opener_code_through()
    {
        string path = _temp.Combine("never-written.zip");

        Result<VerifiedArchive> result = await _verifier.VerifyAsync(path, null, TestContext.Current.CancellationToken);

        Assert.Equal(ErrorCode.ArchiveNotFound, result.Error!.Code);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-271")]
    public async Task A_broken_manifest_is_a_manifest_failure_and_a_reserved_folder_without_one_is_never_read_as_legacy()
    {
        byte[] data = "payload"u8.ToArray();
        string broken = CraftRaw("broken.zip", [("a.dat", data), (ArchivePayload.ManifestEntryName, "{ not json"u8.ToArray())]);
        string absent = CraftRaw("absent.zip", [("a.dat", data), (".savegamebunker/other.txt", data)]);

        Result<VerifiedArchive> brokenResult = await _verifier.VerifyAsync(broken, null, TestContext.Current.CancellationToken);
        Result<VerifiedArchive> absentResult = await _verifier.VerifyAsync(absent, null, TestContext.Current.CancellationToken);

        Assert.Equal(ErrorCode.ArchiveManifestInvalid, brokenResult.Error!.Code);
        Assert.Equal(ErrorCode.ArchiveManifestInvalid, absentResult.Error!.Code);
    }

    // ------------------------------------------------------------------ order, names, empty

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-272")]
    public async Task Verification_does_not_depend_on_entry_order()
    {
        byte[] a = "alpha"u8.ToArray();
        byte[] b = "beta"u8.ToArray();
        Manifest manifest = Manifest(("a.dat", a), ("dir/b.dat", b));
        string first = Craft("first.zip", [("a.dat", a), ("dir/b.dat", b)], manifest, manifestFirst: true);
        string last = Craft("last.zip", [("dir/b.dat", b), ("a.dat", a)], manifest);

        Result<VerifiedArchive> firstResult = await _verifier.VerifyAsync(first, null, TestContext.Current.CancellationToken);
        Result<VerifiedArchive> lastResult = await _verifier.VerifyAsync(last, null, TestContext.Current.CancellationToken);

        Assert.True(firstResult.IsSuccess, firstResult.Error?.Detail);
        Assert.True(lastResult.IsSuccess, lastResult.Error?.Detail);
        Assert.Equal(2, firstResult.Value!.Entries);
        Assert.Equal(a.Length + b.Length, lastResult.Value!.PayloadBytes);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-273")]
    public async Task Entry_names_without_the_UTF_8_flag_are_decoded_as_UTF_8_and_matched_to_the_manifest()
    {
        byte[] data = "payload"u8.ToArray();
        string name = "caf\u00e9/\u00e9\U0001F600.dat";
        string path = Craft("flagged.zip", [(name, data)], Manifest((name, data)));
        byte[] bytes = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);

        // Clear bit 11 in every local (flags at +6) and central (flags at +8) header: the bytes stay UTF-8,
        // but a reader that takes the machine's code page for an unflagged name would now garble them.
        byte[] unflagged = ClearUtf8Flag(bytes);
        Assert.NotEqual(bytes, unflagged);
        string plain = _temp.Combine("unflagged.zip");
        await File.WriteAllBytesAsync(plain, unflagged, TestContext.Current.CancellationToken);

        Result<VerifiedArchive> result = await _verifier.VerifyAsync(plain, null, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Error?.Detail);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-274")]
    public async Task A_v2_archive_with_only_empty_folders_verifies()
    {
        string path = Craft("folders.zip", [], Manifest(["saves", "saves/slots"]), directories: ["saves", "saves/slots"]);

        Result<VerifiedArchive> result = await _verifier.VerifyAsync(path, null, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Error?.Detail);
        Assert.Equal(0, result.Value!.Entries);
        Assert.NotNull(result.Value.Manifest);
    }

    // ------------------------------------------------------------------ legacy

    [Theory]
    [InlineData("v1", "plain.zip", 2)]
    [InlineData("v1", "partial.zip", 1)]
    [InlineData("v1", "pre-restore.zip", 2)]
    [InlineData("v1", "renamed-by-user.zip", 2)]
    [InlineData("v1", "collision-a.zip", 2)]
    [InlineData("v1", "collision-b.zip", 2)]
    [InlineData("crafted", "empty.zip", 0)]
    [Trait("Behavior", "BHV-BACKUP-275")]
    public async Task A_legacy_archive_without_a_manifest_verifies_by_its_names_and_lengths(string folder, string fixture, int entries)
    {
        string path = Fixture(folder, fixture);

        Result<VerifiedArchive> result = await _verifier.VerifyAsync(path, null, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Error?.Detail);
        Assert.Null(result.Value!.Manifest);
        Assert.Equal(entries, result.Value.Entries);
    }

    [Theory]
    [InlineData("case-pair.zip")]
    [InlineData("hostile-names.zip")]
    [Trait("Behavior", "BHV-BACKUP-275")]
    public async Task A_legacy_archive_with_a_colliding_or_refused_name_is_corrupt(string fixture)
    {
        string path = Fixture("crafted", fixture);

        Result<VerifiedArchive> result = await _verifier.VerifyAsync(path, null, TestContext.Current.CancellationToken);

        AssertCorrupt(result, path);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-336")]
    public async Task A_legacy_archive_holding_the_nfc_and_the_nfd_spelling_verifies_because_they_are_two_files()
    {
        string path = Fixture("crafted", "nfc-nfd.zip");

        Result<VerifiedArchive> result = await _verifier.VerifyAsync(path, null, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Error?.Detail);
        Assert.Equal(2, result.Value!.Entries);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-336")]
    public async Task A_v2_archive_holding_the_nfc_and_the_nfd_spelling_verifies_against_its_manifest()
    {
        byte[] composed = "composed"u8.ToArray();
        byte[] decomposed = "decomposed"u8.ToArray();
        string path = Craft(
            "nfc-nfd-v2.zip",
            [("\u00e9.dat", composed), ("e\u0301.dat", decomposed)],
            Manifest(("\u00e9.dat", composed), ("e\u0301.dat", decomposed)));

        Result<VerifiedArchive> result = await _verifier.VerifyAsync(path, null, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Error?.Detail);
        Assert.Equal(2, result.Value!.Entries);
    }

    // ------------------------------------------------------------------ cancellation, progress

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-276")]
    public async Task Cancelling_mid_verify_throws_and_leaves_no_handle_open()
    {
        byte[] data = [.. Enumerable.Range(0, 600_000).Select(i => (byte)((i * 7) % 256))];
        string path = Craft("big.zip", [("big.dat", data)], Manifest(("big.dat", data)));
        using CancellationTokenSource cts = new();
        List<long> reports = [];

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _verifier.VerifyAsync(path, new SyncProgress(value => { reports.Add(value); cts.Cancel(); }), cts.Token));

        Assert.NotEmpty(reports);
        File.Delete(path);
        Assert.False(File.Exists(path));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-276")]
    public async Task Progress_reports_the_cumulative_payload_bytes_read()
    {
        byte[] a = [.. Enumerable.Range(0, 200_000).Select(i => (byte)i)];
        byte[] b = "tail"u8.ToArray();
        string path = Craft("progress.zip", [("a.dat", a), ("b.dat", b)], Manifest(("a.dat", a), ("b.dat", b)));
        List<long> reports = [];

        Result<VerifiedArchive> result = await _verifier.VerifyAsync(path, new SyncProgress(reports.Add), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Error?.Detail);
        Assert.Equal(a.Length + b.Length, reports[^1]);
        Assert.Equal(reports.Order(), reports);
    }

    // ------------------------------------------------------------------ helpers

    private static void AssertCorrupt(Result<VerifiedArchive> result, string path)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCode.ArchiveCorrupt, result.Error!.Code);
        Assert.Equal([path], result.Error.Arguments);
        Assert.False(string.IsNullOrWhiteSpace(result.Error.Detail), "A refusal names its reason.");
    }

    private static byte[] Flip(byte[] bytes, int index)
    {
        byte[] copy = [.. bytes];
        copy[index] ^= 0xFF;
        return copy;
    }

    private static byte[] ClearUtf8Flag(byte[] bytes)
    {
        byte[] copy = [.. bytes];
        for (int i = 0; i + 10 < copy.Length; i++)
        {
            if (copy[i] == 'P' && copy[i + 1] == 'K' && copy[i + 2] == 3 && copy[i + 3] == 4)
            {
                copy[i + 7] &= 0xF7;
            }
            else if (copy[i] == 'P' && copy[i + 1] == 'K' && copy[i + 2] == 1 && copy[i + 3] == 2)
            {
                copy[i + 9] &= 0xF7;
            }
        }

        return copy;
    }

    private static Manifest Manifest(params (string Path, byte[] Data)[] files) => Manifest([], files);

    private static Manifest Manifest(string[] emptyDirectories, params (string Path, byte[] Data)[] files) =>
        SavegameBunker.Core.Backup.Manifest.Create(
            "game",
            "tpl",
            Stamp,
            [.. files.Select(f => new ManifestFile(f.Path, f.Data.Length, Stamp, Convert.ToHexStringLower(SHA256.HashData(f.Data))))],
            emptyDirectories,
            [],
            []);

    private string Craft(
        string fileName,
        (string Name, byte[] Data)[] entries,
        Manifest manifest,
        CompressionLevel level = CompressionLevel.NoCompression,
        bool manifestFirst = false,
        string[]? directories = null)
    {
        string path = _temp.Combine(fileName);
        using FileStream stream = File.Create(path);
        using ZipArchive zip = new(stream, ZipArchiveMode.Create, leaveOpen: false, Utf8);
        if (manifestFirst)
        {
            AddManifest(zip, manifest);
        }

        foreach ((string name, byte[] data) in entries)
        {
            using Stream target = zip.CreateEntry(name, level).Open();
            target.Write(data);
        }

        foreach (string directory in directories ?? [])
        {
            zip.CreateEntry(directory + "/", CompressionLevel.NoCompression);
        }

        if (!manifestFirst)
        {
            AddManifest(zip, manifest);
        }

        return path;
    }

    private string CraftRaw(string fileName, (string Name, byte[] Data)[] entries)
    {
        string path = _temp.Combine(fileName);
        using FileStream stream = File.Create(path);
        using ZipArchive zip = new(stream, ZipArchiveMode.Create, leaveOpen: false, Utf8);
        foreach ((string name, byte[] data) in entries)
        {
            using Stream target = zip.CreateEntry(name, CompressionLevel.NoCompression).Open();
            target.Write(data);
        }

        return path;
    }

    private static void AddManifest(ZipArchive zip, Manifest manifest)
    {
        using Stream target = zip.CreateEntry(ArchivePayload.ManifestEntryName, CompressionLevel.Optimal).Open();
        target.Write(ManifestJson.Serialize(manifest));
    }

    private static string Fixture(string folder, string fixture) =>
        Path.Combine(RepoPaths.Tests, "SavegameBunker.Acceptance", "Fixtures", "archives", folder, fixture);

    private sealed class SyncProgress(Action<long> report) : IProgress<long>
    {
        public void Report(long value) => report(value);
    }
}
