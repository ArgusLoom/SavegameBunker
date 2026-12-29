using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Time.Testing;
using SavegameBunker.Core.Backup;
using SavegameBunker.Core.IO;
using SavegameBunker.Core.Outcomes;
using SavegameBunker.Core.Paths;
using SavegameBunker.Core.Tests.IO;

namespace SavegameBunker.Core.Tests.Backup;

/// <summary>
/// <see cref="ArchiveWriter"/>: stages an archive whose manifest is built from the bytes the seam packed, not
/// from the walk (BAK-01, BAK-02), and reads the same archive back through <see cref="ArchiveVerifier"/>.
/// </summary>
public sealed class ArchiveWriterTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 11, 8, 0, 0, TimeSpan.Zero));
    private readonly ArchiveWriter _writer;
    private readonly ArchiveVerifier _verifier;

    public ArchiveWriterTests()
    {
        PhysicalFileOperations files = new(_clock);
        _writer = new ArchiveWriter(files, _clock);
        _verifier = new ArchiveVerifier(files, _clock);
    }

    public void Dispose() => _temp.Dispose();

    private string Save => _temp.Combine("save");

    private string Archives => _temp.Combine("archives", "game");

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-260")]
    public async Task A_walked_tree_is_staged_with_its_files_at_the_root_and_a_manifest_of_the_packed_hashes_and_verifies()
    {
        Write("a.dat", "alpha");
        Write("nested/deep/b.dat", "beta beta beta");
        Write("nested/c.txt", "gamma");
        Directory.CreateDirectory(Archives);
        WalkResult walk = SnapshotWalker.Walk(Save, CancellationToken.None);

        StagingResult result = await _writer.WriteStagingAsync(Archives, walk, "game", "%DOCUMENTS%/Game", null, TestContext.Current.CancellationToken);

        StagingResult.Written written = Assert.IsType<StagingResult.Written>(result);
        Assert.Equal(Archives, Path.GetDirectoryName(written.StagingPath));
        Assert.EndsWith(".zip.tmp", written.StagingPath, StringComparison.Ordinal);
        Assert.StartsWith(".", Path.GetFileName(written.StagingPath), StringComparison.Ordinal);
        Assert.Equal(3, written.Manifest.Files.Count);
        Assert.True(written.Manifest.IsComplete);
        Assert.Empty(written.Manifest.ChangedWhileRead);
        Assert.Equal(new DateTime(2026, 12, 11, 8, 0, 0, DateTimeKind.Utc), written.Manifest.CreatedUtc);
        foreach (ManifestFile file in written.Manifest.Files)
        {
            byte[] onDisk = await File.ReadAllBytesAsync(Path.Combine(Save, file.Path.Replace('/', Path.DirectorySeparatorChar)), TestContext.Current.CancellationToken);
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(onDisk)), file.Sha256);
            Assert.Equal(onDisk.Length, file.Length);
        }

        await using (ZipArchive zip = await ZipFile.OpenReadAsync(written.StagingPath, TestContext.Current.CancellationToken))
        {
            Assert.Equal(
                [ArchivePayload.ManifestEntryName, "a.dat", "nested/c.txt", "nested/deep/b.dat"],
                zip.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal));
        }

        Result<VerifiedArchive> verified = await _verifier.VerifyAsync(written.StagingPath, null, TestContext.Current.CancellationToken);

        Assert.True(verified.IsSuccess, verified.Error?.Detail);
        Assert.Equal(3, verified.Value!.Entries);
        Assert.Equal(written.Manifest.Files.Sum(f => f.Length), verified.Value.PayloadBytes);
        Assert.Equal([written.StagingPath], Directory.GetFiles(Archives));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-365")]
    public async Task A_file_that_opens_but_cannot_be_read_is_left_out_and_named_and_the_others_are_archived()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock a locked byte range fails a read only on Windows");
        }

        Write("a.dat", "alpha");
        Write("b.dat", "locked");
        Write("c.dat", "gamma");
        Write("d.dat", "locked too");
        Directory.CreateDirectory(Archives);
        WalkResult walk = SnapshotWalker.Walk(Save, CancellationToken.None);
        using FileStream b = HoldRange("b.dat");
        using FileStream d = HoldRange("d.dat");

        StagingResult result = await _writer.WriteStagingAsync(Archives, walk, "game", "D:/Save", null, TestContext.Current.CancellationToken);

        StagingResult.Written written = Assert.IsType<StagingResult.Written>(result);
        Assert.Equal(["a.dat", "c.dat"], written.Manifest.Files.Select(file => file.Path));
        Assert.Equal(["b.dat", "d.dat"], written.Manifest.Skipped.Select(path => path.RelativePath));
        Assert.True((await _verifier.VerifyAsync(written.StagingPath, null, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.Equal([written.StagingPath], Directory.GetFiles(Archives));
    }

    // Shares everything, so the open works, and locks the bytes, so the read does not.
    private FileStream HoldRange(string name)
    {
        FileStream hold = new(Path.Combine(Save, name), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
#pragma warning disable CA1416 // The caller skips every system but Windows.
        hold.Lock(0, hold.Length);
#pragma warning restore CA1416
        return hold;
    }

    // ------------------------------------------------------------------ BAK-02: the manifest describes the packed bytes

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-261")]
    public async Task A_file_rewritten_between_the_walk_and_the_pack_is_archived_with_the_packed_bytes_and_listed_as_changed_and_the_archive_still_verifies()
    {
        Write("a.dat", "0123456789");
        Write("b.dat", "short");
        Write("c.dat", "untouched");
        Directory.CreateDirectory(Archives);
        WalkResult walk = SnapshotWalker.Walk(Save, CancellationToken.None);
        FileEntry walkedA = walk.Snapshot.Files.Single(f => f.RelativePath == "a.dat");

        // Same length, different content and time; and a different length.
        Write("a.dat", "9876543210");
        File.SetLastWriteTimeUtc(Path.Combine(Save, "a.dat"), walkedA.LastWriteUtc.AddMinutes(5));
        Write("b.dat", "short and now much longer");

        StagingResult.Written written = Assert.IsType<StagingResult.Written>(
            await _writer.WriteStagingAsync(Archives, walk, "game", "tpl", null, TestContext.Current.CancellationToken));

        Assert.Equal(["a.dat", "b.dat"], written.Manifest.ChangedWhileRead);
        ManifestFile a = written.Manifest.Files.Single(f => f.Path == "a.dat");
        ManifestFile b = written.Manifest.Files.Single(f => f.Path == "b.dat");
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData("9876543210"u8)), a.Sha256);
        Assert.Equal(10, a.Length);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData("short and now much longer"u8)), b.Sha256);
        Assert.Equal("short and now much longer".Length, b.Length);
        Assert.Equal(walkedA.LastWriteUtc, a.LastWriteUtc);

        Result<VerifiedArchive> verified = await _verifier.VerifyAsync(written.StagingPath, null, TestContext.Current.CancellationToken);
        Assert.True(verified.IsSuccess, verified.Error?.Detail);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-262")]
    public async Task A_source_that_cannot_be_opened_is_skipped_with_its_reason_and_the_manifest_is_incomplete_and_the_archive_verifies()
    {
        RequireWindowsLock();
        Write("a.dat", "alpha");
        Write("locked.dat", "held by a game");
        Directory.CreateDirectory(Archives);
        WalkResult walk = SnapshotWalker.Walk(Save, CancellationToken.None);

        StagingResult result;
        using (FileStream hold = new(Path.Combine(Save, "locked.dat"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            result = await _writer.WriteStagingAsync(Archives, walk, "game", "tpl", null, TestContext.Current.CancellationToken);
        }

        StagingResult.Written written = Assert.IsType<StagingResult.Written>(result);
        Assert.False(written.Manifest.IsComplete);
        UnreadablePath skipped = Assert.Single(written.Manifest.Skipped);
        Assert.Equal(new UnreadablePath("locked.dat", UnreadableReason.SharingViolation), skipped);
        Assert.Equal(["a.dat"], written.Manifest.Files.Select(f => f.Path));
        await using (ZipArchive zip = await ZipFile.OpenReadAsync(written.StagingPath, TestContext.Current.CancellationToken))
        {
            Assert.DoesNotContain(zip.Entries, e => e.FullName == "locked.dat");
        }

        Result<VerifiedArchive> verified = await _verifier.VerifyAsync(written.StagingPath, null, TestContext.Current.CancellationToken);
        Assert.True(verified.IsSuccess, verified.Error?.Detail);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-263")]
    public async Task When_every_source_fails_to_open_the_result_is_all_unreadable_and_no_staging_file_is_left()
    {
        RequireWindowsLock();
        Write("a.dat", "alpha");
        Write("dir/b.dat", "beta");
        Directory.CreateDirectory(Archives);
        WalkResult walk = SnapshotWalker.Walk(Save, CancellationToken.None);

        StagingResult result;
        using (FileStream holdA = new(Path.Combine(Save, "a.dat"), FileMode.Open, FileAccess.Read, FileShare.None))
        using (FileStream holdB = new(Path.Combine(Save, "dir", "b.dat"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            result = await _writer.WriteStagingAsync(Archives, walk, "game", "tpl", null, TestContext.Current.CancellationToken);
        }

        StagingResult.AllUnreadable all = Assert.IsType<StagingResult.AllUnreadable>(result);
        Assert.Equal(["a.dat", "dir/b.dat"], all.Skipped.Select(s => s.RelativePath).Order(StringComparer.Ordinal));
        Assert.All(all.Skipped, s => Assert.Equal(UnreadableReason.SharingViolation, s.Reason));
        Assert.Empty(Directory.GetFiles(Archives, "*.zip*"));
        Assert.Empty(Directory.GetFileSystemEntries(Archives));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-264")]
    public async Task Entry_names_are_UTF_8_with_the_language_encoding_flag_and_round_trip_through_write_and_verify()
    {
        // A name with a BMP character beyond ASCII, and one with a surrogate pair (an emoji).
        Write("caf\u00e9/\u00e9.dat", "accent");
        Write("\U0001F600.dat", "emoji");
        Directory.CreateDirectory(Archives);
        WalkResult walk = SnapshotWalker.Walk(Save, CancellationToken.None);

        StagingResult.Written written = Assert.IsType<StagingResult.Written>(
            await _writer.WriteStagingAsync(Archives, walk, "game", "tpl", null, TestContext.Current.CancellationToken));

        Assert.Equal(["caf\u00e9/\u00e9.dat", "\U0001F600.dat"], written.Manifest.Files.Select(f => f.Path).Order(StringComparer.Ordinal));
        byte[] raw = await File.ReadAllBytesAsync(written.StagingPath, TestContext.Current.CancellationToken);
        List<(string Name, ushort Flags)> headers = LocalHeaders(raw);
        Assert.Equal(3, headers.Count);

        // Bit 11 is the UTF-8 flag: a reader that honours it never needs the machine's code page.
        Assert.All(headers, header => Assert.True((header.Flags & 0x0800) != 0, $"Bit 11 is not set on '{header.Name}' (flags 0x{header.Flags:X4})."));
        Assert.Contains(headers, h => h.Name == "caf\u00e9/\u00e9.dat");
        Assert.Contains(headers, h => h.Name == "\U0001F600.dat");

        Result<VerifiedArchive> verified = await _verifier.VerifyAsync(written.StagingPath, null, TestContext.Current.CancellationToken);
        Assert.True(verified.IsSuccess, verified.Error?.Detail);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-265")]
    public async Task A_save_set_of_only_an_empty_folder_and_a_zero_byte_file_are_archived_and_verify()
    {
        Directory.CreateDirectory(Path.Combine(Save, "empty"));
        Directory.CreateDirectory(Archives);
        WalkResult onlyFolder = SnapshotWalker.Walk(Save, CancellationToken.None);

        StagingResult.Written folder = Assert.IsType<StagingResult.Written>(
            await _writer.WriteStagingAsync(Archives, onlyFolder, "game", "tpl", null, TestContext.Current.CancellationToken));

        Assert.Empty(folder.Manifest.Files);
        Assert.Equal(["empty"], folder.Manifest.EmptyDirectories);
        Result<VerifiedArchive> folderVerified = await _verifier.VerifyAsync(folder.StagingPath, null, TestContext.Current.CancellationToken);
        Assert.True(folderVerified.IsSuccess, folderVerified.Error?.Detail);
        Assert.Equal(0, folderVerified.Value!.Entries);

        Write("zero.dat", string.Empty);
        WalkResult withZero = SnapshotWalker.Walk(Save, CancellationToken.None);
        StagingResult.Written zero = Assert.IsType<StagingResult.Written>(
            await _writer.WriteStagingAsync(Archives, withZero, "game", "tpl", null, TestContext.Current.CancellationToken));

        ManifestFile file = Assert.Single(zero.Manifest.Files);
        Assert.Equal(0, file.Length);
        Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", file.Sha256);
        Result<VerifiedArchive> zeroVerified = await _verifier.VerifyAsync(zero.StagingPath, null, TestContext.Current.CancellationToken);
        Assert.True(zeroVerified.IsSuccess, zeroVerified.Error?.Detail);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-266")]
    public async Task A_name_no_archive_path_can_spell_is_written_as_the_unrepresentable_marker_so_the_manifest_stays_parseable()
    {
        // The walker keeps names ArchiveEntryPath refuses in its unreadable list under their raw spelling (04-03).
        // Every manifest path list is parsed with that same rule, so the writer must not copy a raw name into one.
        Write("a.dat", "alpha");
        Directory.CreateDirectory(Archives);
        WalkResult real = SnapshotWalker.Walk(Save, CancellationToken.None);
        Snapshot withRaw = Snapshot.Create(
            real.Snapshot.Root,
            Presence.Present,
            real.Snapshot.Files,
            [],
            [
                new UnreadablePath("dir/CON", UnreadableReason.Other),
                new UnreadablePath("trailing.", UnreadableReason.Other),
                new UnreadablePath(".", UnreadableReason.Other),
                new UnreadablePath("A.dat", UnreadableReason.Other),
                new UnreadablePath("denied", UnreadableReason.AccessDenied),
            ]);

        StagingResult.Written written = Assert.IsType<StagingResult.Written>(
            await _writer.WriteStagingAsync(Archives, new WalkResult(withRaw, []), "game", "tpl", null, TestContext.Current.CancellationToken));

        Assert.False(written.Manifest.IsComplete);
        Assert.Equal(
            [
                new UnreadablePath(".savegamebunker/unrepresentable", UnreadableReason.Other),
                new UnreadablePath("A.dat", UnreadableReason.Other),
                new UnreadablePath("denied", UnreadableReason.AccessDenied),
            ],
            written.Manifest.Skipped);

        // The manifest inside the archive parses, and the whole archive verifies.
        await using (ZipArchive zip = await ZipFile.OpenReadAsync(written.StagingPath, TestContext.Current.CancellationToken))
        {
            await using Stream entry = await zip.GetEntry(ArchivePayload.ManifestEntryName)!.OpenAsync(TestContext.Current.CancellationToken);
            using MemoryStream bytes = new();
            await entry.CopyToAsync(bytes, TestContext.Current.CancellationToken);
            Assert.True(ManifestJson.Parse(bytes.ToArray(), written.StagingPath).IsSuccess);
        }

        Result<VerifiedArchive> verified = await _verifier.VerifyAsync(written.StagingPath, null, TestContext.Current.CancellationToken);
        Assert.True(verified.IsSuccess, verified.Error?.Detail);
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-267")]
    public async Task Cancelling_while_files_are_packed_removes_the_staging_file_and_rethrows_the_cancellation()
    {
        Write("big.dat", new string('x', 400_000));
        Write("other.dat", "more");
        Directory.CreateDirectory(Archives);
        WalkResult walk = SnapshotWalker.Walk(Save, CancellationToken.None);
        using CancellationTokenSource cts = new();
        CancelOnFirstReport progress = new(cts);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _writer.WriteStagingAsync(Archives, walk, "game", "tpl", progress, cts.Token));

        Assert.True(progress.Reported);
        Assert.Empty(Directory.GetFileSystemEntries(Archives));
    }

    [Fact]
    [Trait("Behavior", "BHV-BACKUP-268")]
    public async Task A_missing_archive_folder_is_a_write_failure_not_an_exception()
    {
        Write("a.dat", "alpha");
        WalkResult walk = SnapshotWalker.Walk(Save, CancellationToken.None);

        StagingResult.Failed failed = Assert.IsType<StagingResult.Failed>(
            await _writer.WriteStagingAsync(Archives, walk, "game", "tpl", null, TestContext.Current.CancellationToken));

        Assert.Equal(ErrorCode.WriteFailed, failed.Error.Code);
        Assert.False(Directory.Exists(Archives));
    }

    private static void RequireWindowsLock()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("platform: file-lock an exclusive handle blocks other opens only on Windows");
        }
    }

    // The local file headers in order: signature, flags at +6, compressed size at +18, name and extra lengths at +26 and +28.
    private static List<(string Name, ushort Flags)> LocalHeaders(byte[] zip)
    {
        List<(string, ushort)> headers = [];
        int position = 0;
        while (position + 30 <= zip.Length && BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(position)) == 0x04034b50)
        {
            ushort flags = BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(position + 6));
            Assert.Equal(0, flags & 0x0008);
            uint compressed = BinaryPrimitives.ReadUInt32LittleEndian(zip.AsSpan(position + 18));
            ushort nameLength = BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(position + 26));
            ushort extraLength = BinaryPrimitives.ReadUInt16LittleEndian(zip.AsSpan(position + 28));
            headers.Add((new UTF8Encoding(false).GetString(zip, position + 30, nameLength), flags));
            position += 30 + nameLength + extraLength + (int)compressed;
        }

        return headers;
    }

    private sealed class CancelOnFirstReport(CancellationTokenSource source) : IProgress<long>
    {
        public bool Reported { get; private set; }

        public void Report(long value)
        {
            Reported = true;
            source.Cancel();
        }
    }

    private void Write(string relative, string content)
    {
        string path = Path.Combine(Save, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
